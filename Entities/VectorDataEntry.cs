using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ChatbotPlatform.Entities;

/// <summary>
/// Vector Store용 데이터 엔티티 (MSSQL 저장용)
/// </summary>
public class VectorDataEntry
{
    [Key]
    [MaxLength(36)] // Guid 문자열 길이
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// 테넌트 ID (멀티테넌트 격리용)
    /// </summary>
    [Required]
    public int TenantId { get; set; }

    /// <summary>
    /// 카테고리 (personal_schedule, guest_info, notice, document 등)
    /// </summary>
    [Required]
    [MaxLength(50)]
    public string Category { get; set; } = string.Empty;

    /// <summary>
    /// 엔티티 타입 (GUEST, SCHEDULE, NOTICE 등)
    /// </summary>
    [MaxLength(50)]
    public string? EntityType { get; set; }

    /// <summary>
    /// 엔티티 ID (guest_123, schedule_456 등)
    /// </summary>
    [MaxLength(200)]
    public string? EntityId { get; set; }

    /// <summary>
    /// 원본 텍스트 (검색된 결과로 반환)
    /// </summary>
    [Required]
    public string Content { get; set; } = string.Empty;

    /// <summary>
    /// 벡터 임베딩 (byte 배열로 저장)
    /// </summary>
    [Required]
    public byte[] EmbeddingData { get; set; } = Array.Empty<byte>();

    /// <summary>
    /// 메타데이터 (JSON 직렬화)
    /// </summary>
    public string? MetadataJson { get; set; }

    /// <summary>
    /// 접근 레벨 (public, private)
    /// </summary>
    [MaxLength(20)]
    public string AccessLevel { get; set; } = "public";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // Navigation
    public Tenant? Tenant { get; set; }

    /// <summary>
    /// 임베딩을 float[] 형식으로 접근 (NotMapped - DB 컬럼 아님)
    /// </summary>
    [NotMapped]
    public float[] Embedding
    {
        get => ConvertByteArrayToFloatArray(EmbeddingData);
        set => EmbeddingData = ConvertFloatArrayToByteArray(value);
    }

    // --- 바이트 배열 <-> Float 배열 변환 헬퍼 ---
    public static byte[] ConvertFloatArrayToByteArray(float[] floatArray)
    {
        if (floatArray == null || floatArray.Length == 0) return Array.Empty<byte>();
        var byteArray = new byte[floatArray.Length * sizeof(float)];
        Buffer.BlockCopy(floatArray, 0, byteArray, 0, byteArray.Length);
        return byteArray;
    }

    public static float[] ConvertByteArrayToFloatArray(byte[] byteArray)
    {
        if (byteArray == null || byteArray.Length == 0 || byteArray.Length % sizeof(float) != 0)
            return Array.Empty<float>();
        var floatArray = new float[byteArray.Length / sizeof(float)];
        Buffer.BlockCopy(byteArray, 0, floatArray, 0, byteArray.Length);
        return floatArray;
    }
}
