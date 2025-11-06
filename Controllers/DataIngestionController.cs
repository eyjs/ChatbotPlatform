using ChatbotPlatform.Data;
using ChatbotPlatform.Entities;
using ChatbotPlatform.Interfaces;
using ChatbotPlatform.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace ChatbotPlatform.Controllers;

/// <summary>
/// 데이터 수집 API 컨트롤러
/// </summary>
[ApiController]
[Route("api/ingestion")]
public class DataIngestionController : ControllerBase
{
    private readonly ChatbotDbContext _dbContext;
    private readonly ITemplateRenderingService _templateService;
    private readonly IEmbeddingService _embeddingService;
    private readonly IVectorStore _vectorStore;
    private readonly ILogger<DataIngestionController> _logger;

    public DataIngestionController(
        ChatbotDbContext dbContext,
        ITemplateRenderingService templateService,
        IEmbeddingService embeddingService,
        IVectorStore vectorStore,
        ILogger<DataIngestionController> logger)
    {
        _dbContext = dbContext;
        _templateService = templateService;
        _embeddingService = embeddingService;
        _vectorStore = vectorStore;
        _logger = logger;
    }

    /// <summary>
    /// 스키마 등록
    /// </summary>
    [HttpPost("register-schema")]
    public async Task<ActionResult<TenantDataSchema>> RegisterSchema([FromBody] RegisterSchemaRequest request)
    {
        var tenant = HttpContext.Items["Tenant"] as Tenant;
        if (tenant == null)
        {
            return Unauthorized(new { error = "Invalid API Key" });
        }

        // 템플릿 유효성 검증
        var fieldNames = request.Fields.Select(f => f.Name).ToList();
        var (isValid, errorMessage) = _templateService.ValidateTemplate(request.Template, fieldNames);

        if (!isValid)
        {
            return BadRequest(new { error = $"Invalid template: {errorMessage}" });
        }

        // 기존 스키마가 있는지 확인
        var existingSchema = await _dbContext.TenantDataSchemas
            .FirstOrDefaultAsync(s => s.TenantId == tenant.Id && s.DataType == request.DataType);

        if (existingSchema != null)
        {
            // 업데이트
            existingSchema.DisplayName = request.DisplayName;
            existingSchema.FieldsJson = JsonSerializer.Serialize(request.Fields);
            existingSchema.Template = request.Template;
            existingSchema.UpdatedAt = DateTime.UtcNow;

            _logger.LogInformation(
                "Updated schema for tenant {TenantId}, DataType: {DataType}",
                tenant.Id,
                request.DataType);
        }
        else
        {
            // 새로 생성
            var schema = new TenantDataSchema
            {
                TenantId = tenant.Id,
                DataType = request.DataType,
                DisplayName = request.DisplayName,
                FieldsJson = JsonSerializer.Serialize(request.Fields),
                Template = request.Template,
                CreatedAt = DateTime.UtcNow
            };

            _dbContext.TenantDataSchemas.Add(schema);

            _logger.LogInformation(
                "Created new schema for tenant {TenantId}, DataType: {DataType}",
                tenant.Id,
                request.DataType);
        }

        await _dbContext.SaveChangesAsync();

        var savedSchema = await _dbContext.TenantDataSchemas
            .FirstOrDefaultAsync(s => s.TenantId == tenant.Id && s.DataType == request.DataType);

        return Ok(savedSchema);
    }

    /// <summary>
    /// Structured 데이터 수집
    /// </summary>
    [HttpPost("ingest-structured")]
    public async Task<ActionResult<IngestionResponse>> IngestStructuredData([FromBody] IngestStructuredDataRequest request)
    {
        var tenant = HttpContext.Items["Tenant"] as Tenant;
        if (tenant == null)
        {
            return Unauthorized(new { error = "Invalid API Key" });
        }

        // 스키마 확인
        var schema = await _dbContext.TenantDataSchemas
            .FirstOrDefaultAsync(s => s.TenantId == tenant.Id && s.DataType == request.DataType);

        if (schema == null)
        {
            return BadRequest(new
            {
                error = $"Schema not found for DataType: {request.DataType}. Please register schema first."
            });
        }

        // Ingestion Job 생성
        var job = new IngestionJob
        {
            TenantId = tenant.Id,
            JobType = "structured",
            DataType = request.DataType,
            Status = "processing",
            RecordCount = request.Records.Count,
            StartedAt = DateTime.UtcNow
        };

        _dbContext.IngestionJobs.Add(job);
        await _dbContext.SaveChangesAsync();

        try
        {
            // 템플릿으로 텍스트 렌더링
            var renderedTexts = _templateService.RenderBatch(schema.Template, request.Records);

            _logger.LogInformation(
                "Rendered {Count} records for tenant {TenantId}, DataType: {DataType}",
                renderedTexts.Count,
                tenant.Id,
                request.DataType);

            // 임베딩 생성 및 벡터 저장
            var vectorCount = 0;
            var documents = new List<VectorDocumentInput>();

            for (int i = 0; i < renderedTexts.Count; i++)
            {
                var text = renderedTexts[i];
                if (string.IsNullOrWhiteSpace(text))
                {
                    _logger.LogWarning("Skipping empty rendered text for record {Index}", i);
                    continue;
                }

                // 임베딩 생성
                var embedding = await _embeddingService.GenerateEmbeddingAsync(text);

                // 메타데이터 구성
                var metadata = new Dictionary<string, object>
                {
                    { "dataType", request.DataType },
                    { "index", i }
                };

                // 원본 레코드 데이터를 메타데이터에 추가
                if (request.Records[i] != null)
                {
                    foreach (var kvp in request.Records[i])
                    {
                        metadata[$"data_{kvp.Key}"] = kvp.Value;
                    }
                }

                // 추가 메타데이터 병합
                if (request.Metadata != null)
                {
                    foreach (var kvp in request.Metadata)
                    {
                        metadata[$"meta_{kvp.Key}"] = kvp.Value;
                    }
                }

                documents.Add(new VectorDocumentInput
                {
                    TenantId = tenant.Id,
                    Content = text,
                    Embedding = embedding,
                    Metadata = metadata
                });

                vectorCount++;
            }

            // 벡터 저장소에 일괄 저장
            var documentIds = await _vectorStore.AddDocumentsAsync(documents);

            _logger.LogInformation(
                "Stored {Count} vectors for tenant {TenantId}, DataType: {DataType}",
                documentIds.Count,
                tenant.Id,
                request.DataType);

            // Job 완료 처리
            job.Status = "completed";
            job.VectorCount = vectorCount;
            job.CompletedAt = DateTime.UtcNow;
            await _dbContext.SaveChangesAsync();

            return Ok(new IngestionResponse
            {
                Success = true,
                IngestedCount = request.Records.Count,
                VectorCount = vectorCount,
                JobId = job.Id.ToString(),
                Message = $"Successfully ingested {vectorCount} vectors from {request.Records.Count} records"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during data ingestion for tenant {TenantId}", tenant.Id);

            // Job 실패 처리
            job.Status = "failed";
            job.ErrorMessage = ex.Message;
            job.CompletedAt = DateTime.UtcNow;
            await _dbContext.SaveChangesAsync();

            return StatusCode(500, new IngestionResponse
            {
                Success = false,
                IngestedCount = 0,
                VectorCount = 0,
                JobId = job.Id.ToString(),
                Message = $"Ingestion failed: {ex.Message}"
            });
        }
    }

    /// <summary>
    /// 테넌트의 스키마 목록 조회
    /// </summary>
    [HttpGet("schemas")]
    public async Task<ActionResult<List<TenantDataSchema>>> GetSchemas()
    {
        var tenant = HttpContext.Items["Tenant"] as Tenant;
        if (tenant == null)
        {
            return Unauthorized(new { error = "Invalid API Key" });
        }

        var schemas = await _dbContext.TenantDataSchemas
            .Where(s => s.TenantId == tenant.Id)
            .OrderByDescending(s => s.CreatedAt)
            .ToListAsync();

        return Ok(schemas);
    }

    /// <summary>
    /// 특정 스키마 조회
    /// </summary>
    [HttpGet("schemas/{dataType}")]
    public async Task<ActionResult<TenantDataSchema>> GetSchema(string dataType)
    {
        var tenant = HttpContext.Items["Tenant"] as Tenant;
        if (tenant == null)
        {
            return Unauthorized(new { error = "Invalid API Key" });
        }

        var schema = await _dbContext.TenantDataSchemas
            .FirstOrDefaultAsync(s => s.TenantId == tenant.Id && s.DataType == dataType);

        if (schema == null)
        {
            return NotFound(new { error = $"Schema not found for DataType: {dataType}" });
        }

        return Ok(schema);
    }

    /// <summary>
    /// 수집 작업 이력 조회
    /// </summary>
    [HttpGet("jobs")]
    public async Task<ActionResult<List<IngestionJob>>> GetJobs([FromQuery] int limit = 10)
    {
        var tenant = HttpContext.Items["Tenant"] as Tenant;
        if (tenant == null)
        {
            return Unauthorized(new { error = "Invalid API Key" });
        }

        var jobs = await _dbContext.IngestionJobs
            .Where(j => j.TenantId == tenant.Id)
            .OrderByDescending(j => j.StartedAt)
            .Take(limit)
            .ToListAsync();

        return Ok(jobs);
    }

    /// <summary>
    /// 특정 작업 조회
    /// </summary>
    [HttpGet("jobs/{jobId}")]
    public async Task<ActionResult<IngestionJob>> GetJob(int jobId)
    {
        var tenant = HttpContext.Items["Tenant"] as Tenant;
        if (tenant == null)
        {
            return Unauthorized(new { error = "Invalid API Key" });
        }

        var job = await _dbContext.IngestionJobs
            .FirstOrDefaultAsync(j => j.Id == jobId && j.TenantId == tenant.Id);

        if (job == null)
        {
            return NotFound(new { error = $"Job not found: {jobId}" });
        }

        return Ok(job);
    }
}
