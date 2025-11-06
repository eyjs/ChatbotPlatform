using ChatbotPlatform.Entities;
using ChatbotPlatform.Interfaces;
using ChatbotPlatform.Models;
using Microsoft.AspNetCore.Mvc;

namespace ChatbotPlatform.Controllers;

/// <summary>
/// Knowledge Graph 데이터 수집 API
/// </summary>
[ApiController]
[Route("api/graph")]
public class GraphIngestionController : ControllerBase
{
    private readonly IKnowledgeGraphStore _graphStore;
    private readonly ILogger<GraphIngestionController> _logger;

    public GraphIngestionController(
        IKnowledgeGraphStore graphStore,
        ILogger<GraphIngestionController> logger)
    {
        _graphStore = graphStore;
        _logger = logger;
    }

    /// <summary>
    /// 엔티티 생성
    /// </summary>
    [HttpPost("entities")]
    public async Task<ActionResult<GraphEntity>> CreateEntity([FromBody] CreateEntityRequest request)
    {
        var tenant = HttpContext.Items["Tenant"] as Tenant;
        if (tenant == null)
        {
            return Unauthorized(new { error = "Invalid API Key" });
        }

        try
        {
            var entity = await _graphStore.CreateEntityAsync(tenant.Id, request);
            return Ok(entity);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating entity");
            return StatusCode(500, new { error = ex.Message });
        }
    }

    /// <summary>
    /// 관계 생성
    /// </summary>
    [HttpPost("relationships")]
    public async Task<ActionResult<GraphRelationship>> CreateRelationship([FromBody] CreateRelationshipRequest request)
    {
        var tenant = HttpContext.Items["Tenant"] as Tenant;
        if (tenant == null)
        {
            return Unauthorized(new { error = "Invalid API Key" });
        }

        try
        {
            var relationship = await _graphStore.CreateRelationshipAsync(tenant.Id, request);
            return Ok(relationship);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating relationship");
            return StatusCode(500, new { error = ex.Message });
        }
    }

    /// <summary>
    /// 배치 수집 (엔티티 + 관계)
    /// </summary>
    [HttpPost("batch")]
    public async Task<ActionResult> BatchIngest([FromBody] BatchGraphIngestionRequest request)
    {
        var tenant = HttpContext.Items["Tenant"] as Tenant;
        if (tenant == null)
        {
            return Unauthorized(new { error = "Invalid API Key" });
        }

        try
        {
            var (entitiesCreated, relationshipsCreated) = await _graphStore.BatchIngestAsync(tenant.Id, request);

            return Ok(new
            {
                success = true,
                entitiesCreated,
                relationshipsCreated,
                message = $"Created {entitiesCreated} entities and {relationshipsCreated} relationships"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during batch ingestion");
            return StatusCode(500, new { error = ex.Message });
        }
    }

    /// <summary>
    /// 엔티티 조회
    /// </summary>
    [HttpGet("entities/{entityId}")]
    public async Task<ActionResult<GraphEntity>> GetEntity(string entityId)
    {
        var tenant = HttpContext.Items["Tenant"] as Tenant;
        if (tenant == null)
        {
            return Unauthorized(new { error = "Invalid API Key" });
        }

        var entity = await _graphStore.GetEntityAsync(tenant.Id, entityId);
        if (entity == null)
        {
            return NotFound(new { error = $"Entity not found: {entityId}" });
        }

        return Ok(entity);
    }

    /// <summary>
    /// 엔티티 목록 조회 (타입별)
    /// </summary>
    [HttpGet("entities/type/{entityType}")]
    public async Task<ActionResult<List<GraphEntity>>> GetEntitiesByType(string entityType)
    {
        var tenant = HttpContext.Items["Tenant"] as Tenant;
        if (tenant == null)
        {
            return Unauthorized(new { error = "Invalid API Key" });
        }

        var entities = await _graphStore.GetEntitiesByTypeAsync(tenant.Id, entityType);
        return Ok(entities);
    }

    /// <summary>
    /// 그래프 탐색
    /// </summary>
    [HttpPost("traverse")]
    public async Task<ActionResult<GraphTraversalResult>> TraverseGraph([FromBody] GraphTraversalRequest request)
    {
        var tenant = HttpContext.Items["Tenant"] as Tenant;
        if (tenant == null)
        {
            return Unauthorized(new { error = "Invalid API Key" });
        }

        try
        {
            var result = await _graphStore.TraverseGraphAsync(tenant.Id, request);
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during graph traversal");
            return StatusCode(500, new { error = ex.Message });
        }
    }

    /// <summary>
    /// 사용자 컨텍스트 조회
    /// </summary>
    [HttpGet("user-context/{userId}")]
    public async Task<ActionResult<GraphTraversalResult>> GetUserContext(string userId, [FromQuery] int maxDepth = 2)
    {
        var tenant = HttpContext.Items["Tenant"] as Tenant;
        if (tenant == null)
        {
            return Unauthorized(new { error = "Invalid API Key" });
        }

        try
        {
            var result = await _graphStore.GetUserContextAsync(tenant.Id, userId, maxDepth);
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving user context for {UserId}", userId);
            return StatusCode(500, new { error = ex.Message });
        }
    }

    /// <summary>
    /// 연결된 엔티티 찾기
    /// </summary>
    [HttpGet("entities/{entityId}/connected/{targetType}")]
    public async Task<ActionResult<List<GraphEntity>>> FindConnectedEntities(
        string entityId,
        string targetType,
        [FromQuery] string? relationshipType = null,
        [FromQuery] int maxDepth = 3)
    {
        var tenant = HttpContext.Items["Tenant"] as Tenant;
        if (tenant == null)
        {
            return Unauthorized(new { error = "Invalid API Key" });
        }

        try
        {
            var entities = await _graphStore.FindConnectedEntitiesAsync(
                tenant.Id,
                entityId,
                targetType,
                relationshipType,
                maxDepth);

            return Ok(entities);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error finding connected entities");
            return StatusCode(500, new { error = ex.Message });
        }
    }

    /// <summary>
    /// 엔티티 삭제
    /// </summary>
    [HttpDelete("entities/{entityId}")]
    public async Task<ActionResult> DeleteEntity(string entityId)
    {
        var tenant = HttpContext.Items["Tenant"] as Tenant;
        if (tenant == null)
        {
            return Unauthorized(new { error = "Invalid API Key" });
        }

        var deleted = await _graphStore.DeleteEntityAsync(tenant.Id, entityId);
        if (!deleted)
        {
            return NotFound(new { error = $"Entity not found: {entityId}" });
        }

        return Ok(new { success = true, message = $"Entity deleted: {entityId}" });
    }

    /// <summary>
    /// 테넌트의 모든 그래프 데이터 삭제
    /// </summary>
    [HttpDelete("all")]
    public async Task<ActionResult> DeleteAllGraphData()
    {
        var tenant = HttpContext.Items["Tenant"] as Tenant;
        if (tenant == null)
        {
            return Unauthorized(new { error = "Invalid API Key" });
        }

        var deletedCount = await _graphStore.DeleteTenantGraphAsync(tenant.Id);

        return Ok(new
        {
            success = true,
            deletedCount,
            message = $"Deleted {deletedCount} graph items for tenant {tenant.Name}"
        });
    }
}
