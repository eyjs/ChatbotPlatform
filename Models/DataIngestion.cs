namespace ChatbotPlatform.Models;

/// <summary>
/// 스키마 등록 요청
/// </summary>
public class RegisterSchemaRequest
{
    public string DataType { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public List<SchemaField> Fields { get; set; } = new();
    public string Template { get; set; } = string.Empty;
}

public class SchemaField
{
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = "string";
    public bool Searchable { get; set; } = true;
    public double Weight { get; set; } = 1.0;
}

/// <summary>
/// Structured 데이터 수집 요청
/// </summary>
public class IngestStructuredDataRequest
{
    public string DataType { get; set; } = string.Empty;
    public List<Dictionary<string, object>> Records { get; set; } = new();
    public Dictionary<string, object>? Metadata { get; set; }
}

/// <summary>
/// 데이터 수집 응답
/// </summary>
public class IngestionResponse
{
    public bool Success { get; set; }
    public int IngestedCount { get; set; }
    public int VectorCount { get; set; }
    public string JobId { get; set; } = string.Empty;
    public string? Message { get; set; }
}
