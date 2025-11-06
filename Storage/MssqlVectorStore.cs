using ChatbotPlatform.Data;
using ChatbotPlatform.Entities;
using ChatbotPlatform.Interfaces;
using Microsoft.EntityFrameworkCore;
using System.Numerics;
using System.Text.Json;

namespace ChatbotPlatform.Storage;

/// <summary>
/// MSSQL 기반 Vector Store (멀티테넌트 지원)
/// </summary>
public class MssqlVectorStore : IVectorStore
{
    private readonly ChatbotDbContext _dbContext;
    private readonly ILogger<MssqlVectorStore> _logger;

    public MssqlVectorStore(ChatbotDbContext dbContext, ILogger<MssqlVectorStore> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<string> AddDocumentAsync(
        int tenantId,
        string content,
        float[] embedding,
        Dictionary<string, object>? metadata = null)
    {
        var entry = new VectorDataEntry
        {
            TenantId = tenantId,
            Content = content,
            Embedding = embedding,
            Category = ExtractMetadataValue(metadata, "category", "default"),
            EntityType = ExtractMetadataValue(metadata, "entityType"),
            EntityId = ExtractMetadataValue(metadata, "entityId"),
            AccessLevel = ExtractMetadataValue(metadata, "accessLevel", "public"),
            MetadataJson = metadata != null
                ? JsonSerializer.Serialize(metadata, new JsonSerializerOptions { WriteIndented = false })
                : null,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        _dbContext.VectorDataEntries.Add(entry);
        await _dbContext.SaveChangesAsync();

        _logger.LogInformation(
            "Document added: ID={Id}, Tenant={TenantId}, Category={Category}",
            entry.Id, tenantId, entry.Category);

        return entry.Id;
    }

    public async Task<List<string>> AddDocumentsAsync(List<VectorDocumentInput> documents)
    {
        var ids = new List<string>();
        var entities = new List<VectorDataEntry>();

        foreach (var doc in documents)
        {
            var entry = new VectorDataEntry
            {
                TenantId = doc.TenantId,
                Content = doc.Content,
                Embedding = doc.Embedding,
                Category = ExtractMetadataValue(doc.Metadata, "category", "default"),
                EntityType = ExtractMetadataValue(doc.Metadata, "entityType"),
                EntityId = ExtractMetadataValue(doc.Metadata, "entityId"),
                AccessLevel = ExtractMetadataValue(doc.Metadata, "accessLevel", "public"),
                MetadataJson = doc.Metadata != null
                    ? JsonSerializer.Serialize(doc.Metadata, new JsonSerializerOptions { WriteIndented = false })
                    : null,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            entities.Add(entry);
            ids.Add(entry.Id);
        }

        if (!entities.Any())
        {
            _logger.LogWarning("No valid documents to add");
            return ids;
        }

        _dbContext.VectorDataEntries.AddRange(entities);
        await _dbContext.SaveChangesAsync();

        _logger.LogInformation("Added {Count} documents to MSSQL", entities.Count);
        return ids;
    }

    public async Task<List<VectorSearchResult>> SearchAsync(
        float[] queryEmbedding,
        int tenantId,
        int topK = 5,
        Dictionary<string, object>? filter = null)
    {
        // 1. 테넌트 필터링
        IQueryable<VectorDataEntry> query = _dbContext.VectorDataEntries
            .AsNoTracking()
            .Where(v => v.TenantId == tenantId);

        // 2. 추가 필터 적용
        if (filter != null)
        {
            foreach (var (key, value) in filter)
            {
                switch (key.ToLower())
                {
                    case "category":
                        if (value is string categoryValue)
                            query = query.Where(v => v.Category == categoryValue);
                        break;

                    case "entitytype":
                        if (value is string entityTypeValue)
                            query = query.Where(v => v.EntityType == entityTypeValue);
                        break;

                    case "entityid":
                        if (value is string entityIdValue)
                            query = query.Where(v => v.EntityId == entityIdValue);
                        break;

                    case "accesslevel":
                        if (value is string accessLevelValue)
                            query = query.Where(v => v.AccessLevel == accessLevelValue);
                        break;
                }
            }
        }

        // 3. 후보 벡터를 메모리로 로드
        List<VectorDataEntry> candidates;
        try
        {
            candidates = await query.ToListAsync();
            _logger.LogDebug(
                "Loaded {Count} candidate vectors for tenant {TenantId}",
                candidates.Count, tenantId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading candidate vectors from DB");
            return new List<VectorSearchResult>();
        }

        if (!candidates.Any() || queryEmbedding == null || queryEmbedding.Length == 0)
        {
            _logger.LogDebug("No candidates or invalid query embedding");
            return new List<VectorSearchResult>();
        }

        // 4. 쿼리 벡터 준비
        Vector<float> queryVec;
        float queryMagnitude;
        try
        {
            queryVec = new Vector<float>(queryEmbedding);
            queryMagnitude = MathF.Sqrt(Vector.Dot(queryVec, queryVec));
            if (queryMagnitude == 0f)
                throw new ArgumentException("Query vector magnitude cannot be zero");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating query vector");
            return new List<VectorSearchResult>();
        }

        // 5. 메모리 내 유사도 계산
        var resultsWithScores = new List<(VectorDataEntry Candidate, double Score)>();

        foreach (var candidate in candidates)
        {
            try
            {
                if (candidate.EmbeddingData == null || candidate.EmbeddingData.Length == 0)
                    continue;

                var candidateEmbedding = candidate.Embedding;
                if (candidateEmbedding.Length != queryEmbedding.Length)
                {
                    _logger.LogWarning(
                        "Dimension mismatch for document {Id}: {CandidateLen} vs {QueryLen}",
                        candidate.Id, candidateEmbedding.Length, queryEmbedding.Length);
                    continue;
                }

                Vector<float> candidateVec = new Vector<float>(candidateEmbedding);
                float candidateMagnitude = MathF.Sqrt(Vector.Dot(candidateVec, candidateVec));

                if (candidateMagnitude == 0f) continue;

                var dotProduct = Vector.Dot(queryVec, candidateVec);
                var score = dotProduct / (queryMagnitude * candidateMagnitude);

                // NaN 처리
                if (float.IsNaN(score))
                    score = dotProduct > 0 ? 1.0f : -1.0f;

                resultsWithScores.Add((candidate, (double)score));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error calculating similarity for document {Id}", candidate.Id);
            }
        }

        // 6. 결과 정렬 및 반환
        var finalResults = resultsWithScores
            .Where(r => r.Score >= 0)
            .OrderByDescending(r => r.Score)
            .Take(topK)
            .Select(r => new VectorSearchResult
            {
                Id = r.Candidate.Id,
                Content = r.Candidate.Content,
                Score = r.Score,
                Metadata = r.Candidate.MetadataJson != null
                    ? JsonSerializer.Deserialize<Dictionary<string, object>>(r.Candidate.MetadataJson)
                    : null
            })
            .ToList();

        _logger.LogInformation(
            "Vector search completed: {ResultCount} results from {CandidateCount} candidates",
            finalResults.Count, candidates.Count);

        return finalResults;
    }

    public async Task<bool> DeleteDocumentAsync(string documentId)
    {
        try
        {
            int affectedRows = await _dbContext.VectorDataEntries
                .Where(v => v.Id == documentId)
                .ExecuteDeleteAsync();

            bool deleted = affectedRows > 0;
            if (deleted)
                _logger.LogInformation("Document deleted: {DocumentId}", documentId);
            else
                _logger.LogWarning("Document not found: {DocumentId}", documentId);

            return deleted;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting document {DocumentId}", documentId);
            return false;
        }
    }

    public async Task<int> DeleteTenantDocumentsAsync(int tenantId)
    {
        try
        {
            int deletedCount = await _dbContext.VectorDataEntries
                .Where(v => v.TenantId == tenantId)
                .ExecuteDeleteAsync();

            _logger.LogInformation(
                "Deleted {Count} documents for tenant {TenantId}",
                deletedCount, tenantId);

            return deletedCount;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting documents for tenant {TenantId}", tenantId);
            throw;
        }
    }

    // ===== Helper Methods =====

    private string? ExtractMetadataValue(
        Dictionary<string, object>? metadata,
        string key,
        string? defaultValue = null)
    {
        if (metadata == null || !metadata.TryGetValue(key, out var value))
            return defaultValue;

        if (value is string strValue)
            return strValue;

        if (value is JsonElement jsonElement && jsonElement.ValueKind == JsonValueKind.String)
            return jsonElement.GetString();

        return value?.ToString() ?? defaultValue;
    }
}
