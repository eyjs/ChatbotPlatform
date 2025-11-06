namespace ChatbotPlatform.Entities;

/// <summary>
/// Knowledge Graph 엣지 (엔티티 간 관계)
/// </summary>
public class GraphRelationship
{
    public int Id { get; set; }
    public int TenantId { get; set; }

    /// <summary>
    /// 시작 엔티티 ID
    /// </summary>
    public int FromEntityId { get; set; }

    /// <summary>
    /// 종료 엔티티 ID
    /// </summary>
    public int ToEntityId { get; set; }

    /// <summary>
    /// 관계 타입
    /// 예: HAS_CONTRACT, EARNED, MANAGES, SCHEDULED_FOR, REPORTS_TO, BELONGS_TO
    /// </summary>
    public string RelationshipType { get; set; } = string.Empty;

    /// <summary>
    /// 관계 속성 (JSON)
    /// 예: {"startDate": "2024-01-01", "endDate": "2024-12-31", "status": "active"}
    /// </summary>
    public string? PropertiesJson { get; set; }

    /// <summary>
    /// 가중치 (관계의 강도, 우선순위 등)
    /// </summary>
    public double Weight { get; set; } = 1.0;

    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    // Navigation
    public Tenant? Tenant { get; set; }
    public GraphEntity? FromEntity { get; set; }
    public GraphEntity? ToEntity { get; set; }
}
