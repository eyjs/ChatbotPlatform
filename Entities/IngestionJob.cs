namespace ChatbotPlatform.Entities;

/// <summary>
/// 데이터 수집 작업 이력
/// </summary>
public class IngestionJob
{
    public int Id { get; set; }
    public int TenantId { get; set; }

    /// <summary>
    /// 작업 타입 (structured, document, webhook)
    /// </summary>
    public string JobType { get; set; } = string.Empty;

    /// <summary>
    /// 데이터 타입 (guest, schedule 등)
    /// </summary>
    public string? DataType { get; set; }

    /// <summary>
    /// 상태 (processing, completed, failed)
    /// </summary>
    public string Status { get; set; } = "processing";

    /// <summary>
    /// 처리한 레코드 수
    /// </summary>
    public int RecordCount { get; set; }

    /// <summary>
    /// 생성된 벡터 수
    /// </summary>
    public int VectorCount { get; set; }

    /// <summary>
    /// 에러 메시지
    /// </summary>
    public string? ErrorMessage { get; set; }

    public DateTime StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }

    // Navigation
    public Tenant? Tenant { get; set; }
}
