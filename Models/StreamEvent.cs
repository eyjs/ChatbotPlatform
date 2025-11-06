namespace ChatbotPlatform.Models;

public class StreamEvent
{
    public string Type { get; set; } = string.Empty;
    public object? Content { get; set; }
}

public class StreamStartEvent
{
    public string RequestId { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; }
}

public class StreamDoneEvent
{
    public string RequestId { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; }
    public StreamMetadata Metadata { get; set; } = new();
}

public class StreamMetadata
{
    public int Tokens { get; set; }
    public long DurationMs { get; set; }
    public string LlmProvider { get; set; } = string.Empty;
}

public class StreamErrorEvent
{
    public string Message { get; set; } = string.Empty;
    public string? Details { get; set; }
}
