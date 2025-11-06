using ChatbotPlatform.Data;
using ChatbotPlatform.Entities;
using ChatbotPlatform.Interfaces;
using ChatbotPlatform.Models;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace ChatbotPlatform.Storage;

/// <summary>
/// MSSQL 기반 Knowledge Graph 저장소
/// </summary>
public class KnowledgeGraphStore : IKnowledgeGraphStore
{
    private readonly ChatbotDbContext _dbContext;
    private readonly ILogger<KnowledgeGraphStore> _logger;

    public KnowledgeGraphStore(ChatbotDbContext dbContext, ILogger<KnowledgeGraphStore> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    // ====== 엔티티 관리 ======

    public async Task<GraphEntity> CreateEntityAsync(int tenantId, CreateEntityRequest request)
    {
        // 중복 확인
        var existing = await _dbContext.GraphEntities
            .FirstOrDefaultAsync(e => e.TenantId == tenantId && e.EntityId == request.EntityId);

        if (existing != null)
        {
            _logger.LogWarning("Entity already exists: {EntityId}", request.EntityId);
            return existing;
        }

        var entity = new GraphEntity
        {
            TenantId = tenantId,
            EntityType = request.EntityType,
            EntityId = request.EntityId,
            DisplayName = request.DisplayName,
            PropertiesJson = JsonSerializer.Serialize(request.Properties),
            MetadataJson = request.Metadata != null ? JsonSerializer.Serialize(request.Metadata) : null,
            CreatedAt = DateTime.UtcNow
        };

        _dbContext.GraphEntities.Add(entity);
        await _dbContext.SaveChangesAsync();

        _logger.LogInformation("Created entity: {EntityType}/{EntityId}", entity.EntityType, entity.EntityId);
        return entity;
    }

    public async Task<GraphEntity?> GetEntityAsync(int tenantId, string entityId)
    {
        return await _dbContext.GraphEntities
            .FirstOrDefaultAsync(e => e.TenantId == tenantId && e.EntityId == entityId);
    }

    public async Task<GraphEntity?> GetEntityByIdAsync(int id)
    {
        return await _dbContext.GraphEntities.FindAsync(id);
    }

    public async Task<List<GraphEntity>> GetEntitiesByTypeAsync(int tenantId, string entityType)
    {
        return await _dbContext.GraphEntities
            .Where(e => e.TenantId == tenantId && e.EntityType == entityType)
            .ToListAsync();
    }

    public async Task<GraphEntity> UpdateEntityAsync(int tenantId, string entityId, Dictionary<string, object> properties)
    {
        var entity = await GetEntityAsync(tenantId, entityId);
        if (entity == null)
        {
            throw new InvalidOperationException($"Entity not found: {entityId}");
        }

        entity.PropertiesJson = JsonSerializer.Serialize(properties);
        entity.UpdatedAt = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync();

        _logger.LogInformation("Updated entity: {EntityId}", entityId);
        return entity;
    }

    public async Task<bool> DeleteEntityAsync(int tenantId, string entityId)
    {
        var entity = await GetEntityAsync(tenantId, entityId);
        if (entity == null)
        {
            return false;
        }

        // 관련된 관계도 삭제
        var relationships = await _dbContext.GraphRelationships
            .Where(r => r.FromEntityId == entity.Id || r.ToEntityId == entity.Id)
            .ToListAsync();

        _dbContext.GraphRelationships.RemoveRange(relationships);
        _dbContext.GraphEntities.Remove(entity);

        await _dbContext.SaveChangesAsync();

        _logger.LogInformation("Deleted entity: {EntityId} and {Count} relationships", entityId, relationships.Count);
        return true;
    }

    // ====== 관계 관리 ======

    public async Task<GraphRelationship> CreateRelationshipAsync(int tenantId, CreateRelationshipRequest request)
    {
        var fromEntity = await GetEntityAsync(tenantId, request.FromEntityId);
        var toEntity = await GetEntityAsync(tenantId, request.ToEntityId);

        if (fromEntity == null || toEntity == null)
        {
            throw new InvalidOperationException($"Entity not found: {request.FromEntityId} or {request.ToEntityId}");
        }

        var relationship = new GraphRelationship
        {
            TenantId = tenantId,
            FromEntityId = fromEntity.Id,
            ToEntityId = toEntity.Id,
            RelationshipType = request.RelationshipType,
            PropertiesJson = request.Properties != null ? JsonSerializer.Serialize(request.Properties) : null,
            Weight = request.Weight,
            CreatedAt = DateTime.UtcNow
        };

        _dbContext.GraphRelationships.Add(relationship);
        await _dbContext.SaveChangesAsync();

        _logger.LogInformation(
            "Created relationship: {From} -{Type}-> {To}",
            request.FromEntityId,
            request.RelationshipType,
            request.ToEntityId);

        return relationship;
    }

    public async Task<List<GraphRelationship>> GetRelationshipsFromEntityAsync(int entityId, string? relationshipType = null)
    {
        var query = _dbContext.GraphRelationships
            .Where(r => r.FromEntityId == entityId);

        if (!string.IsNullOrEmpty(relationshipType))
        {
            query = query.Where(r => r.RelationshipType == relationshipType);
        }

        return await query.Include(r => r.ToEntity).ToListAsync();
    }

    public async Task<List<GraphRelationship>> GetRelationshipsToEntityAsync(int entityId, string? relationshipType = null)
    {
        var query = _dbContext.GraphRelationships
            .Where(r => r.ToEntityId == entityId);

        if (!string.IsNullOrEmpty(relationshipType))
        {
            query = query.Where(r => r.RelationshipType == relationshipType);
        }

        return await query.Include(r => r.FromEntity).ToListAsync();
    }

    public async Task<bool> DeleteRelationshipAsync(int relationshipId)
    {
        var relationship = await _dbContext.GraphRelationships.FindAsync(relationshipId);
        if (relationship == null)
        {
            return false;
        }

        _dbContext.GraphRelationships.Remove(relationship);
        await _dbContext.SaveChangesAsync();

        _logger.LogInformation("Deleted relationship: {Id}", relationshipId);
        return true;
    }

    // ====== 그래프 탐색 ======

    public async Task<GraphTraversalResult> TraverseGraphAsync(int tenantId, GraphTraversalRequest request)
    {
        var startEntity = await GetEntityAsync(tenantId, request.StartEntityId);
        if (startEntity == null)
        {
            throw new InvalidOperationException($"Start entity not found: {request.StartEntityId}");
        }

        return await BfsTraversal(startEntity, request);
    }

    public async Task<GraphTraversalResult> GetUserContextAsync(int tenantId, string userId, int maxDepth = 2)
    {
        var request = new GraphTraversalRequest
        {
            StartEntityId = userId,
            MaxDepth = maxDepth
        };

        return await TraverseGraphAsync(tenantId, request);
    }

    public async Task<List<GraphEntity>> FindConnectedEntitiesAsync(
        int tenantId,
        string entityId,
        string targetEntityType,
        string? relationshipType = null,
        int maxDepth = 3)
    {
        var traversalRequest = new GraphTraversalRequest
        {
            StartEntityId = entityId,
            RelationshipType = relationshipType,
            MaxDepth = maxDepth,
            EntityTypeFilter = new List<string> { targetEntityType }
        };

        var result = await TraverseGraphAsync(tenantId, traversalRequest);

        return result.Nodes
            .Where(n => n.EntityType == targetEntityType)
            .Select(n => new GraphEntity
            {
                Id = n.Id,
                EntityType = n.EntityType,
                EntityId = n.EntityId,
                DisplayName = n.DisplayName,
                PropertiesJson = JsonSerializer.Serialize(n.Properties)
            })
            .ToList();
    }

    // ====== 배치 작업 ======

    public async Task<(int EntitiesCreated, int RelationshipsCreated)> BatchIngestAsync(
        int tenantId,
        BatchGraphIngestionRequest request)
    {
        var entitiesCreated = 0;
        var relationshipsCreated = 0;

        // 1. 엔티티 생성
        foreach (var entityRequest in request.Entities)
        {
            await CreateEntityAsync(tenantId, entityRequest);
            entitiesCreated++;
        }

        // 2. 관계 생성
        foreach (var relationshipRequest in request.Relationships)
        {
            await CreateRelationshipAsync(tenantId, relationshipRequest);
            relationshipsCreated++;
        }

        _logger.LogInformation(
            "Batch ingestion completed: {Entities} entities, {Relationships} relationships",
            entitiesCreated,
            relationshipsCreated);

        return (entitiesCreated, relationshipsCreated);
    }

    public async Task<int> DeleteTenantGraphAsync(int tenantId)
    {
        var relationships = await _dbContext.GraphRelationships
            .Where(r => r.TenantId == tenantId)
            .ToListAsync();

        var entities = await _dbContext.GraphEntities
            .Where(e => e.TenantId == tenantId)
            .ToListAsync();

        _dbContext.GraphRelationships.RemoveRange(relationships);
        _dbContext.GraphEntities.RemoveRange(entities);

        await _dbContext.SaveChangesAsync();

        var totalDeleted = entities.Count + relationships.Count;
        _logger.LogInformation("Deleted {Count} graph items for tenant {TenantId}", totalDeleted, tenantId);

        return totalDeleted;
    }

    // ====== Private Helper Methods ======

    /// <summary>
    /// BFS(너비 우선 탐색) 알고리즘으로 그래프 탐색
    /// </summary>
    private async Task<GraphTraversalResult> BfsTraversal(GraphEntity startEntity, GraphTraversalRequest request)
    {
        var result = new GraphTraversalResult();
        var visited = new HashSet<int>();
        var queue = new Queue<(GraphEntity Entity, int Depth)>();

        queue.Enqueue((startEntity, 0));
        visited.Add(startEntity.Id);

        while (queue.Count > 0)
        {
            var (currentEntity, depth) = queue.Dequeue();

            // 필터 적용
            if (request.EntityTypeFilter != null && request.EntityTypeFilter.Any())
            {
                if (!request.EntityTypeFilter.Contains(currentEntity.EntityType))
                {
                    continue;
                }
            }

            // 노드 추가
            result.Nodes.Add(new GraphNodeDto
            {
                Id = currentEntity.Id,
                EntityType = currentEntity.EntityType,
                EntityId = currentEntity.EntityId,
                DisplayName = currentEntity.DisplayName,
                Properties = JsonSerializer.Deserialize<Dictionary<string, object>>(currentEntity.PropertiesJson) ?? new(),
                Depth = depth
            });

            // 최대 깊이 도달 시 중단
            if (depth >= request.MaxDepth)
            {
                continue;
            }

            // 나가는 관계 탐색
            var outgoingRels = await GetRelationshipsFromEntityAsync(currentEntity.Id, request.RelationshipType);

            foreach (var rel in outgoingRels)
            {
                // 엣지 추가
                result.Edges.Add(new GraphEdgeDto
                {
                    Id = rel.Id,
                    FromEntityId = rel.FromEntityId,
                    ToEntityId = rel.ToEntityId,
                    RelationshipType = rel.RelationshipType,
                    Properties = rel.PropertiesJson != null
                        ? JsonSerializer.Deserialize<Dictionary<string, object>>(rel.PropertiesJson)
                        : null,
                    Weight = rel.Weight
                });

                // 아직 방문하지 않은 노드만 큐에 추가
                if (!visited.Contains(rel.ToEntityId) && rel.ToEntity != null)
                {
                    visited.Add(rel.ToEntityId);
                    queue.Enqueue((rel.ToEntity, depth + 1));
                }
            }
        }

        _logger.LogDebug(
            "BFS traversal completed: {Nodes} nodes, {Edges} edges",
            result.Nodes.Count,
            result.Edges.Count);

        return result;
    }
}
