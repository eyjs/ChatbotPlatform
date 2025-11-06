using ChatbotPlatform.Entities;
using ChatbotPlatform.Services;
using Microsoft.AspNetCore.Mvc;

namespace ChatbotPlatform.Controllers;

/// <summary>
/// Convention 앱 데이터 인제스션 컨트롤러
/// </summary>
[ApiController]
[Route("api/convention-ingestion")]
public class ConventionIngestionController : ControllerBase
{
    private readonly ConventionOntologyService _ontologyService;
    private readonly ILogger<ConventionIngestionController> _logger;

    public ConventionIngestionController(
        ConventionOntologyService ontologyService,
        ILogger<ConventionIngestionController> logger)
    {
        _ontologyService = ontologyService;
        _logger = logger;
    }

    /// <summary>
    /// Convention 전체 데이터 인제스트
    /// </summary>
    /// <remarks>
    /// Convention 앱의 데이터를 Knowledge Graph + Vector Store로 가져옵니다.
    ///
    /// 시나리오: "OOO 주식회사의 행사 전용 챗봇"
    /// - Tenant: OOO 주식회사
    /// - Convention: 특정 행사 (예: 2024 해외 워크샵)
    /// - Guests: 행사 참석자들
    /// - Schedules: 행사 일정
    /// - Notices: 공지사항
    ///
    /// 인제스트 후, 각 Guest는 개인화된 질문을 할 수 있습니다:
    /// - "내 일정 뭐야?"
    /// - "내 정보 알려줘"
    /// - "오늘 일정은?"
    /// </remarks>
    [HttpPost("ingest")]
    [ProducesResponseType(200)]
    [ProducesResponseType(400)]
    public async Task<ActionResult<ConventionIngestionResult>> IngestConvention(
        [FromBody] ConventionDataPayload payload)
    {
        var tenant = HttpContext.Items["Tenant"] as Tenant;
        if (tenant == null)
        {
            return Unauthorized(new { error = "Invalid API Key" });
        }

        if (payload == null)
        {
            return BadRequest(new { error = "No data provided" });
        }

        _logger.LogInformation(
            "Ingesting convention {ConventionId} for tenant {TenantId}",
            payload.ConventionId,
            tenant.Id);

        try
        {
            var result = await _ontologyService.IngestConventionDataAsync(tenant.Id, payload);

            if (result.Success)
            {
                return Ok(result);
            }
            else
            {
                return StatusCode(500, result);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during convention ingestion");

            return StatusCode(500, new ConventionIngestionResult
            {
                Success = false,
                ErrorMessage = ex.Message
            });
        }
    }

    /// <summary>
    /// 단일 Guest 인제스트 (실시간 추가용)
    /// </summary>
    [HttpPost("guests")]
    public async Task<ActionResult> IngestGuest(
        [FromBody] GuestIngestionRequest request)
    {
        var tenant = HttpContext.Items["Tenant"] as Tenant;
        if (tenant == null)
        {
            return Unauthorized(new { error = "Invalid API Key" });
        }

        // 단일 Guest를 Convention 페이로드로 변환
        var payload = new ConventionDataPayload
        {
            ConventionId = request.ConventionId,
            Title = $"Convention {request.ConventionId}",
            StartDate = DateTime.UtcNow,
            EndDate = DateTime.UtcNow.AddDays(3),
            Guests = new List<GuestData> { request.Guest }
        };

        var result = await _ontologyService.IngestConventionDataAsync(tenant.Id, payload);

        return Ok(new
        {
            success = result.Success,
            entitiesCreated = result.EntitiesCreated,
            vectorsCreated = result.VectorsCreated
        });
    }

    /// <summary>
    /// 단일 Schedule 인제스트 (실시간 추가용)
    /// </summary>
    [HttpPost("schedules")]
    public async Task<ActionResult> IngestSchedule(
        [FromBody] ScheduleIngestionRequest request)
    {
        var tenant = HttpContext.Items["Tenant"] as Tenant;
        if (tenant == null)
        {
            return Unauthorized(new { error = "Invalid API Key" });
        }

        var payload = new ConventionDataPayload
        {
            ConventionId = request.ConventionId,
            Title = $"Convention {request.ConventionId}",
            StartDate = DateTime.UtcNow,
            EndDate = DateTime.UtcNow.AddDays(3),
            Schedules = new List<ScheduleData> { request.Schedule }
        };

        var result = await _ontologyService.IngestConventionDataAsync(tenant.Id, payload);

        return Ok(new
        {
            success = result.Success,
            entitiesCreated = result.EntitiesCreated,
            vectorsCreated = result.VectorsCreated
        });
    }

    /// <summary>
    /// 테넌트 데이터 통계 조회
    /// </summary>
    [HttpGet("stats")]
    public async Task<ActionResult<TenantDataStats>> GetStats()
    {
        var tenant = HttpContext.Items["Tenant"] as Tenant;
        if (tenant == null)
        {
            return Unauthorized(new { error = "Invalid API Key" });
        }

        // TODO: 실제 통계 쿼리 구현
        return Ok(new TenantDataStats
        {
            TenantId = tenant.Id,
            TenantName = tenant.Name,
            TotalEntities = 0,
            TotalRelationships = 0,
            TotalVectors = 0,
            EntityTypeCounts = new Dictionary<string, int>(),
            LastIngestionDate = DateTime.UtcNow
        });
    }
}

// ===== Request Models =====

public class GuestIngestionRequest
{
    public int ConventionId { get; set; }
    public GuestData Guest { get; set; } = new();
}

public class ScheduleIngestionRequest
{
    public int ConventionId { get; set; }
    public ScheduleData Schedule { get; set; } = new();
}

public class TenantDataStats
{
    public int TenantId { get; set; }
    public string TenantName { get; set; } = string.Empty;
    public int TotalEntities { get; set; }
    public int TotalRelationships { get; set; }
    public int TotalVectors { get; set; }
    public Dictionary<string, int> EntityTypeCounts { get; set; } = new();
    public DateTime LastIngestionDate { get; set; }
}
