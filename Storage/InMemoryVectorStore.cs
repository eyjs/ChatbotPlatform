using ChatbotPlatform.Interfaces;
using System.Collections.Concurrent;

namespace ChatbotPlatform.Storage;

/// <summary>
/// 메모리 기반 벡터 저장소 (개발/테스트용)
/// </summary>
public class InMemoryVectorStore : IVectorStore
{
    private readonly ConcurrentDictionary<string, VectorDocument> _documents = new();
    private readonly ILogger<InMemoryVectorStore> _logger;

    public InMemoryVectorStore(ILogger<InMemoryVectorStore> logger)
    {
        _logger = logger;
    }

    public Task<string> AddDocumentAsync(
        int tenantId,
        string content,
        float[] embedding,
        Dictionary<string, object>? metadata = null)
    {
        var id = Guid.NewGuid().ToString();
        var doc = new VectorDocument
        {
            Id = id,
            TenantId = tenantId,
            Content = content,
            Embedding = embedding,
            Metadata = metadata ?? new Dictionary<string, object>(),
            CreatedAt = DateTime.UtcNow
        };

        _documents[id] = doc;
        _logger.LogDebug("Added document {Id} for tenant {TenantId}", id, tenantId);

        return Task.FromResult(id);
    }

    public async Task<List<string>> AddDocumentsAsync(List<VectorDocumentInput> documents)
    {
        var ids = new List<string>();

        foreach (var doc in documents)
        {
            var id = await AddDocumentAsync(
                doc.TenantId,
                doc.Content,
                doc.Embedding,
                doc.Metadata
            );
            ids.Add(id);
        }

        _logger.LogInformation("Added {Count} documents", documents.Count);
        return ids;
    }

    public Task<List<VectorSearchResult>> SearchAsync(
        float[] queryEmbedding,
        int tenantId,
        int topK = 5,
        Dictionary<string, object>? filter = null)
    {
        // 테넌트 필터링
        var tenantDocs = _documents.Values
            .Where(d => d.TenantId == tenantId)
            .ToList();

        // 추가 필터 적용
        if (filter != null && filter.Any())
        {
            tenantDocs = tenantDocs.Where(d => MatchesFilter(d, filter)).ToList();
        }

        // 코사인 유사도 계산
        var results = tenantDocs
            .Select(d => new
            {
                Document = d,
                Score = CosineSimilarity(queryEmbedding, d.Embedding)
            })
            .OrderByDescending(r => r.Score)
            .Take(topK)
            .Select(r => new VectorSearchResult
            {
                Id = r.Document.Id,
                Content = r.Document.Content,
                Score = r.Score,
                Metadata = r.Document.Metadata
            })
            .ToList();

        _logger.LogDebug(
            "Search for tenant {TenantId}: {ResultCount} results from {TotalCount} documents",
            tenantId,
            results.Count,
            tenantDocs.Count);

        return Task.FromResult(results);
    }

    public Task<bool> DeleteDocumentAsync(string documentId)
    {
        var removed = _documents.TryRemove(documentId, out _);
        if (removed)
        {
            _logger.LogDebug("Deleted document {Id}", documentId);
        }
        return Task.FromResult(removed);
    }

    public Task<int> DeleteTenantDocumentsAsync(int tenantId)
    {
        var toDelete = _documents.Values
            .Where(d => d.TenantId == tenantId)
            .Select(d => d.Id)
            .ToList();

        var count = 0;
        foreach (var id in toDelete)
        {
            if (_documents.TryRemove(id, out _))
            {
                count++;
            }
        }

        _logger.LogInformation("Deleted {Count} documents for tenant {TenantId}", count, tenantId);
        return Task.FromResult(count);
    }

    private bool MatchesFilter(VectorDocument doc, Dictionary<string, object> filter)
    {
        foreach (var (key, value) in filter)
        {
            if (!doc.Metadata.TryGetValue(key, out var docValue))
            {
                return false;
            }

            if (!docValue.Equals(value))
            {
                return false;
            }
        }

        return true;
    }

    private double CosineSimilarity(float[] a, float[] b)
    {
        if (a.Length != b.Length)
        {
            throw new ArgumentException("Vectors must have the same length");
        }

        double dotProduct = 0;
        double normA = 0;
        double normB = 0;

        for (int i = 0; i < a.Length; i++)
        {
            dotProduct += a[i] * b[i];
            normA += a[i] * a[i];
            normB += b[i] * b[i];
        }

        if (normA == 0 || normB == 0)
        {
            return 0;
        }

        return dotProduct / (Math.Sqrt(normA) * Math.Sqrt(normB));
    }

    private class VectorDocument
    {
        public string Id { get; set; } = string.Empty;
        public int TenantId { get; set; }
        public string Content { get; set; } = string.Empty;
        public float[] Embedding { get; set; } = Array.Empty<float>();
        public Dictionary<string, object> Metadata { get; set; } = new();
        public DateTime CreatedAt { get; set; }
    }
}
