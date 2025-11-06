using ChatbotPlatform.Entities;
using ChatbotPlatform.Models;

namespace ChatbotPlatform.Interfaces;

/// <summary>
/// Knowledge Graph 저장소 인터페이스
/// </summary>
public interface IKnowledgeGraphStore
{
    // ====== 엔티티 관리 ======

    /// <summary>
    /// 엔티티 생성
    /// </summary>
    Task<GraphEntity> CreateEntityAsync(int tenantId, CreateEntityRequest request);

    /// <summary>
    /// 엔티티 조회 (EntityId로)
    /// </summary>
    Task<GraphEntity?> GetEntityAsync(int tenantId, string entityId);

    /// <summary>
    /// 엔티티 조회 (내부 PK로)
    /// </summary>
    Task<GraphEntity?> GetEntityByIdAsync(int id);

    /// <summary>
    /// 엔티티 목록 조회 (타입별)
    /// </summary>
    Task<List<GraphEntity>> GetEntitiesByTypeAsync(int tenantId, string entityType);

    /// <summary>
    /// 엔티티 업데이트
    /// </summary>
    Task<GraphEntity> UpdateEntityAsync(int tenantId, string entityId, Dictionary<string, object> properties);

    /// <summary>
    /// 엔티티 삭제
    /// </summary>
    Task<bool> DeleteEntityAsync(int tenantId, string entityId);

    // ====== 관계 관리 ======

    /// <summary>
    /// 관계 생성
    /// </summary>
    Task<GraphRelationship> CreateRelationshipAsync(int tenantId, CreateRelationshipRequest request);

    /// <summary>
    /// 관계 조회 (엔티티로부터)
    /// </summary>
    Task<List<GraphRelationship>> GetRelationshipsFromEntityAsync(int entityId, string? relationshipType = null);

    /// <summary>
    /// 관계 조회 (엔티티로 향하는)
    /// </summary>
    Task<List<GraphRelationship>> GetRelationshipsToEntityAsync(int entityId, string? relationshipType = null);

    /// <summary>
    /// 관계 삭제
    /// </summary>
    Task<bool> DeleteRelationshipAsync(int relationshipId);

    // ====== 그래프 탐색 ======

    /// <summary>
    /// BFS 방식 그래프 탐색
    /// </summary>
    Task<GraphTraversalResult> TraverseGraphAsync(int tenantId, GraphTraversalRequest request);

    /// <summary>
    /// 사용자 컨텍스트 추출 (특정 깊이까지 연결된 모든 엔티티)
    /// </summary>
    Task<GraphTraversalResult> GetUserContextAsync(int tenantId, string userId, int maxDepth = 2);

    /// <summary>
    /// 특정 타입의 연결된 엔티티 찾기
    /// </summary>
    Task<List<GraphEntity>> FindConnectedEntitiesAsync(
        int tenantId,
        string entityId,
        string targetEntityType,
        string? relationshipType = null,
        int maxDepth = 3);

    // ====== 배치 작업 ======

    /// <summary>
    /// 배치 수집 (엔티티 + 관계)
    /// </summary>
    Task<(int EntitiesCreated, int RelationshipsCreated)> BatchIngestAsync(
        int tenantId,
        BatchGraphIngestionRequest request);

    /// <summary>
    /// 테넌트의 모든 그래프 데이터 삭제
    /// </summary>
    Task<int> DeleteTenantGraphAsync(int tenantId);
}
