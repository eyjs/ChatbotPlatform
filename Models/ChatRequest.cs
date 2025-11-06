namespace ChatbotPlatform.Models;

public class ChatRequest
{
    public string Question { get; set; } = string.Empty;
    public ChatMetadata? Metadata { get; set; }
    public List<ChatMessage>? History { get; set; }
    public ChatOptions? Options { get; set; }
}

public class ChatMetadata
{
    public string Domain { get; set; } = string.Empty;
    public int? ContextId { get; set; }
    public ChatUser? User { get; set; }
    public List<string>? Intents { get; set; }
    public Dictionary<string, object>? Filters { get; set; }
}

public class ChatUser
{
    public string Id { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public Dictionary<string, object>? CustomFields { get; set; }
}

public class ChatMessage
{
    public string Role { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
}

public class ChatOptions
{
    public double? Temperature { get; set; }
    public int? TopK { get; set; }
    public int? MaxTokens { get; set; }
}
