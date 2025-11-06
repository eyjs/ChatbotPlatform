namespace ChatbotPlatform.Entities;

/// <summary>
/// Knowledge Graph 노드 (범용 엔티티)
/// </summary>
public class GraphEntity
{
    public int Id { get; set; }
    public int TenantId { get; set; }

    /// <summary>
    /// 엔티티 타입 (User, Contract, Commission, Customer, Schedule, SalesRecord 등)
    /// </summary>
    public string EntityType { get; set; } = string.Empty;

    /// <summary>
    /// 엔티티 고유 식별자 (클라이언트 시스템의 원본 ID)
    /// </summary>
    public string EntityId { get; set; } = string.Empty;

    /// <summary>
    /// 엔티티 표시 이름
    /// </summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>
    /// 엔티티 속성 (JSON)
    /// 예: {"name": "홍길동", "department": "영업1팀", "salary": 5000000}
    /// </summary>
    public string PropertiesJson { get; set; } = "{}";

    /// <summary>
    /// 검색 가능한 텍스트 (벡터화용)
    /// </summary>
    public string? SearchableText { get; set; }

    /// <summary>
    /// 메타데이터 (분류, 태그 등)
    /// </summary>
    public string? MetadataJson { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    // Navigation
    public Tenant? Tenant { get; set; }
    public ICollection<GraphRelationship> OutgoingRelationships { get; set; } = new List<GraphRelationship>();
    public ICollection<GraphRelationship> IncomingRelationships { get; set; } = new List<GraphRelationship>();
}
