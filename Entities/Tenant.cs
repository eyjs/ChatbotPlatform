namespace ChatbotPlatform.Entities;

public class Tenant
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Domain { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public bool IsActive { get; set; }

    // 설정 (JSON)
    public string SettingsJson { get; set; } = "{}";
    public string MetadataSchemaJson { get; set; } = "{}";

    // LLM Provider
    public string LlmProvider { get; set; } = "llama3";

    // Rate Limit
    public int RequestsPerMinute { get; set; } = 60;
    public int MaxTokensPerDay { get; set; } = 100000;
}
