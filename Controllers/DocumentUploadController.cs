using ChatbotPlatform.Data;
using ChatbotPlatform.Entities;
using ChatbotPlatform.Interfaces;
using ChatbotPlatform.Models;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json;

namespace ChatbotPlatform.Controllers;

/// <summary>
/// 문서 업로드 및 RAG 인제스션 컨트롤러
/// </summary>
[ApiController]
[Route("api/documents")]
public class DocumentUploadController : ControllerBase
{
    private readonly ChatbotDbContext _dbContext;
    private readonly IDocumentParserService _parserService;
    private readonly IEmbeddingService _embeddingService;
    private readonly IVectorStore _vectorStore;
    private readonly IKnowledgeGraphStore _graphStore;
    private readonly ILogger<DocumentUploadController> _logger;

    public DocumentUploadController(
        ChatbotDbContext dbContext,
        IDocumentParserService parserService,
        IEmbeddingService embeddingService,
        IVectorStore vectorStore,
        IKnowledgeGraphStore graphStore,
        ILogger<DocumentUploadController> logger)
    {
        _dbContext = dbContext;
        _parserService = parserService;
        _embeddingService = embeddingService;
        _vectorStore = vectorStore;
        _graphStore = graphStore;
        _logger = logger;
    }

    /// <summary>
    /// 단일 문서 업로드 및 인제스션
    /// </summary>
    [HttpPost("upload")]
    [RequestSizeLimit(100_000_000)] // 100MB
    public async Task<ActionResult<DocumentUploadResponse>> UploadDocument(
        [FromForm] DocumentUploadRequest request)
    {
        var tenant = HttpContext.Items["Tenant"] as Tenant;
        if (tenant == null)
        {
            return Unauthorized(new { error = "Invalid API Key" });
        }

        if (request.File == null || request.File.Length == 0)
        {
            return BadRequest(new { error = "No file provided" });
        }

        var fileName = request.File.FileName;
        var docType = _parserService.GetDocumentType(fileName);

        if (docType == DocumentType.Unknown)
        {
            return BadRequest(new { error = $"Unsupported file type: {Path.GetExtension(fileName)}" });
        }

        _logger.LogInformation(
            "Uploading document: {FileName} ({Size} bytes) for tenant {TenantId}",
            fileName,
            request.File.Length,
            tenant.Id);

        try
        {
            // 1. 파일 파싱
            ParsedDocument parsedDoc;
            using (var stream = request.File.OpenReadStream())
            {
                parsedDoc = docType switch
                {
                    DocumentType.PDF => await _parserService.ParsePdfAsync(stream, fileName),
                    DocumentType.JSON => await _parserService.ParseJsonAsync(stream, fileName),
                    _ => throw new NotSupportedException($"Document type {docType} not supported")
                };
            }

            _logger.LogInformation(
                "Document parsed: {Pages} pages, {Tokens} tokens",
                parsedDoc.TotalPages,
                parsedDoc.TotalTokens);

            // 2. Knowledge Graph에 문서 엔티티 생성
            var documentEntityId = $"doc_{Guid.NewGuid():N}";
            var documentEntity = await _graphStore.CreateEntityAsync(tenant.Id, new CreateEntityRequest
            {
                EntityType = "DOCUMENT",
                EntityId = documentEntityId,
                DisplayName = fileName,
                Properties = new Dictionary<string, object>
                {
                    ["fileName"] = fileName,
                    ["type"] = docType.ToString(),
                    ["totalPages"] = parsedDoc.TotalPages,
                    ["totalTokens"] = parsedDoc.TotalTokens,
                    ["uploadDate"] = DateTime.UtcNow,
                    ["category"] = request.Category ?? "general",
                    ["accessLevel"] = request.AccessLevel ?? "private"
                },
                Metadata = new Dictionary<string, object>
                {
                    ["source"] = "user_upload",
                    ["originalMetadata"] = parsedDoc.Metadata
                }
            });

            // 3. 텍스트 청킹
            var chunks = _parserService.ChunkText(
                parsedDoc.FullText,
                maxTokens: request.MaxChunkTokens ?? 512,
                overlap: request.ChunkOverlap ?? 50);

            _logger.LogInformation("Document chunked into {Count} chunks", chunks.Count);

            // 4. 벡터 임베딩 생성 및 저장
            var vectorDocuments = new List<VectorDocumentInput>();

            foreach (var chunk in chunks)
            {
                var embedding = await _embeddingService.GenerateEmbeddingAsync(chunk.Content);

                // 메타데이터 구성 (온톨로지 기반 필터링용)
                var metadata = new Dictionary<string, object>
                {
                    ["documentId"] = documentEntityId,
                    ["chunkIndex"] = chunk.Index,
                    ["pageNumber"] = chunk.PageNumber,
                    ["category"] = request.Category ?? "general",
                    ["accessLevel"] = request.AccessLevel ?? "private",
                    ["source"] = docType.ToString(),
                    ["uploadDate"] = DateTime.UtcNow
                };

                // 접근 권한 메타데이터 추가
                if (request.AllowedDepartments != null && request.AllowedDepartments.Any())
                {
                    metadata["allowedDepartments"] = request.AllowedDepartments;
                }

                if (request.AllowedUsers != null && request.AllowedUsers.Any())
                {
                    metadata["allowedUsers"] = request.AllowedUsers;
                }

                // 추가 메타데이터 병합
                if (request.CustomMetadata != null)
                {
                    foreach (var kvp in request.CustomMetadata)
                    {
                        metadata[$"custom_{kvp.Key}"] = kvp.Value;
                    }
                }

                vectorDocuments.Add(new VectorDocumentInput
                {
                    TenantId = tenant.Id,
                    Content = chunk.Content,
                    Embedding = embedding,
                    Metadata = metadata
                });

                // Knowledge Graph에 청크 엔티티 생성
                var chunkEntityId = $"{documentEntityId}_chunk_{chunk.Index}";
                await _graphStore.CreateEntityAsync(tenant.Id, new CreateEntityRequest
                {
                    EntityType = "VECTOR_CHUNK",
                    EntityId = chunkEntityId,
                    DisplayName = $"{fileName} - Chunk {chunk.Index}",
                    Properties = new Dictionary<string, object>
                    {
                        ["chunkIndex"] = chunk.Index,
                        ["pageNumber"] = chunk.PageNumber ?? 0,
                        ["tokenCount"] = chunk.TokenCount,
                        ["content"] = chunk.Content.Substring(0, Math.Min(200, chunk.Content.Length)) + "..."
                    }
                });

                // 문서 → 청크 관계 생성
                await _graphStore.CreateRelationshipAsync(tenant.Id, new CreateRelationshipRequest
                {
                    FromEntityId = documentEntityId,
                    ToEntityId = chunkEntityId,
                    RelationshipType = "HAS_CHUNK",
                    Properties = new Dictionary<string, object>
                    {
                        ["order"] = chunk.Index
                    }
                });
            }

            // 5. Vector Store에 일괄 저장
            var documentIds = await _vectorStore.AddDocumentsAsync(vectorDocuments);

            _logger.LogInformation(
                "Stored {Count} vectors for document {DocumentId}",
                documentIds.Count,
                documentEntityId);

            // 6. 접근 권한 관계 생성
            if (request.AllowedUsers != null)
            {
                foreach (var userId in request.AllowedUsers)
                {
                    try
                    {
                        await _graphStore.CreateRelationshipAsync(tenant.Id, new CreateRelationshipRequest
                        {
                            FromEntityId = userId,
                            ToEntityId = documentEntityId,
                            RelationshipType = "HAS_ACCESS_TO"
                        });
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Failed to create access relationship for user {UserId}", userId);
                    }
                }
            }

            if (request.AllowedDepartments != null)
            {
                foreach (var deptId in request.AllowedDepartments)
                {
                    try
                    {
                        await _graphStore.CreateRelationshipAsync(tenant.Id, new CreateRelationshipRequest
                        {
                            FromEntityId = deptId,
                            ToEntityId = documentEntityId,
                            RelationshipType = "HAS_ACCESS_TO"
                        });
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Failed to create access relationship for department {DeptId}", deptId);
                    }
                }
            }

            return Ok(new DocumentUploadResponse
            {
                Success = true,
                DocumentId = documentEntityId,
                FileName = fileName,
                TotalPages = parsedDoc.TotalPages,
                TotalTokens = parsedDoc.TotalTokens,
                ChunkCount = chunks.Count,
                VectorCount = documentIds.Count,
                Message = $"Document '{fileName}' successfully uploaded and indexed"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error uploading document: {FileName}", fileName);

            return StatusCode(500, new DocumentUploadResponse
            {
                Success = false,
                FileName = fileName,
                Message = $"Upload failed: {ex.Message}"
            });
        }
    }

    /// <summary>
    /// 배치 문서 업로드
    /// </summary>
    [HttpPost("upload/batch")]
    [RequestSizeLimit(500_000_000)] // 500MB
    public async Task<ActionResult<BatchUploadResponse>> UploadBatch(
        [FromForm] BatchUploadRequest request)
    {
        var tenant = HttpContext.Items["Tenant"] as Tenant;
        if (tenant == null)
        {
            return Unauthorized(new { error = "Invalid API Key" });
        }

        if (request.Files == null || !request.Files.Any())
        {
            return BadRequest(new { error = "No files provided" });
        }

        _logger.LogInformation(
            "Starting batch upload: {Count} files for tenant {TenantId}",
            request.Files.Count,
            tenant.Id);

        var results = new List<DocumentUploadResponse>();

        foreach (var file in request.Files)
        {
            try
            {
                var uploadRequest = new DocumentUploadRequest
                {
                    File = file,
                    Category = request.Category,
                    AccessLevel = request.AccessLevel,
                    AllowedUsers = request.AllowedUsers,
                    AllowedDepartments = request.AllowedDepartments,
                    MaxChunkTokens = request.MaxChunkTokens,
                    ChunkOverlap = request.ChunkOverlap
                };

                var result = await UploadDocument(uploadRequest);

                if (result.Value != null)
                {
                    results.Add(result.Value);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to upload file: {FileName}", file.FileName);

                results.Add(new DocumentUploadResponse
                {
                    Success = false,
                    FileName = file.FileName,
                    Message = $"Upload failed: {ex.Message}"
                });
            }
        }

        var successCount = results.Count(r => r.Success);

        return Ok(new BatchUploadResponse
        {
            TotalFiles = request.Files.Count,
            SuccessCount = successCount,
            FailureCount = request.Files.Count - successCount,
            Results = results
        });
    }
}

// ===== Request/Response Models =====

public class DocumentUploadRequest
{
    public IFormFile File { get; set; } = null!;
    public string? Category { get; set; }
    public string? AccessLevel { get; set; }
    public List<string>? AllowedUsers { get; set; }
    public List<string>? AllowedDepartments { get; set; }
    public int? MaxChunkTokens { get; set; }
    public int? ChunkOverlap { get; set; }
    public Dictionary<string, object>? CustomMetadata { get; set; }
}

public class BatchUploadRequest
{
    public List<IFormFile> Files { get; set; } = new();
    public string? Category { get; set; }
    public string? AccessLevel { get; set; }
    public List<string>? AllowedUsers { get; set; }
    public List<string>? AllowedDepartments { get; set; }
    public int? MaxChunkTokens { get; set; }
    public int? ChunkOverlap { get; set; }
}

public class DocumentUploadResponse
{
    public bool Success { get; set; }
    public string? DocumentId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public int TotalPages { get; set; }
    public int TotalTokens { get; set; }
    public int ChunkCount { get; set; }
    public int VectorCount { get; set; }
    public string Message { get; set; } = string.Empty;
}

public class BatchUploadResponse
{
    public int TotalFiles { get; set; }
    public int SuccessCount { get; set; }
    public int FailureCount { get; set; }
    public List<DocumentUploadResponse> Results { get; set; } = new();
}
