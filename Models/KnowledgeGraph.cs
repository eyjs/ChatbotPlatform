using ChatbotPlatform.Interfaces;

namespace ChatbotPlatform.Models;

/// <summary>
/// 엔티티 생성 요청
/// </summary>
public class CreateEntityRequest
{
    public string EntityType { get; set; } = string.Empty;
    public string EntityId { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public Dictionary<string, object> Properties { get; set; } = new();
    public Dictionary<string, object>? Metadata { get; set; }
}

/// <summary>
/// 관계 생성 요청
/// </summary>
public class CreateRelationshipRequest
{
    public string FromEntityId { get; set; } = string.Empty;
    public string ToEntityId { get; set; } = string.Empty;
    public string RelationshipType { get; set; } = string.Empty;
    public Dictionary<string, object>? Properties { get; set; }
    public double Weight { get; set; } = 1.0;
}

/// <summary>
/// 배치 수집 요청 (엔티티 + 관계)
/// </summary>
public class BatchGraphIngestionRequest
{
    public List<CreateEntityRequest> Entities { get; set; } = new();
    public List<CreateRelationshipRequest> Relationships { get; set; } = new();
}

/// <summary>
/// 그래프 탐색 요청
/// </summary>
public class GraphTraversalRequest
{
    public string StartEntityId { get; set; } = string.Empty;
    public string? RelationshipType { get; set; }
    public int MaxDepth { get; set; } = 2;
    public List<string>? EntityTypeFilter { get; set; }
}

/// <summary>
/// 그래프 탐색 결과
/// </summary>
public class GraphTraversalResult
{
    public List<GraphNodeDto> Nodes { get; set; } = new();
    public List<GraphEdgeDto> Edges { get; set; } = new();
}

/// <summary>
/// 그래프 노드 DTO
/// </summary>
public class GraphNodeDto
{
    public int Id { get; set; }
    public string EntityType { get; set; } = string.Empty;
    public string EntityId { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public Dictionary<string, object> Properties { get; set; } = new();
    public int Depth { get; set; }
}

/// <summary>
/// 그래프 엣지 DTO
/// </summary>
public class GraphEdgeDto
{
    public int Id { get; set; }
    public int FromEntityId { get; set; }
    public int ToEntityId { get; set; }
    public string RelationshipType { get; set; } = string.Empty;
    public Dictionary<string, object>? Properties { get; set; }
    public double Weight { get; set; }
}

/// <summary>
/// 질문 유형
/// </summary>
public enum QueryType
{
    /// <summary>
    /// 개인 데이터 질문 ("내 월급", "내 수수료")
    /// </summary>
    PersonalData,

    /// <summary>
    /// 관계형 질문 ("내 고객 중...", "내가 담당하는...")
    /// </summary>
    RelationalQuery,

    /// <summary>
    /// 문서 검색 ("규정이 뭐야", "정책은?")
    /// </summary>
    DocumentSearch,

    /// <summary>
    /// 하이브리드 ("내 수수료 계산 방식은?")
    /// </summary>
    Hybrid,

    /// <summary>
    /// 일반 대화
    /// </summary>
    General
}

/// <summary>
/// Intent 분류 결과
/// </summary>
public class IntentClassificationResult
{
    public QueryType QueryType { get; set; }
    public double Confidence { get; set; }
    public string? ExtractedUserId { get; set; }
    public List<string> ExtractedEntities { get; set; } = new();
    public string Reasoning { get; set; } = string.Empty;
}

/// <summary>
/// 하이브리드 검색 결과
/// </summary>
public class HybridSearchResult
{
    public List<GraphNodeDto>? GraphNodes { get; set; }
    public List<VectorSearchResult>? VectorResults { get; set; }
    public string MergedContext { get; set; } = string.Empty;
    public QueryType QueryType { get; set; }
}
