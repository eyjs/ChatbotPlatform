namespace ChatbotPlatform.Entities;

/// <summary>
/// 테넌트별 데이터 스키마 정의
/// </summary>
public class TenantDataSchema
{
    public int Id { get; set; }
    public int TenantId { get; set; }

    /// <summary>
    /// 데이터 타입 (예: "guest", "schedule", "notice")
    /// </summary>
    public string DataType { get; set; } = string.Empty;

    /// <summary>
    /// 표시 이름
    /// </summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>
    /// 필드 정의 (JSON)
    /// </summary>
    public string FieldsJson { get; set; } = "[]";

    /// <summary>
    /// 템플릿 (예: "참석자: {name}, 소속: {affiliation}")
    /// </summary>
    public string Template { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    // Navigation
    public Tenant? Tenant { get; set; }
}
