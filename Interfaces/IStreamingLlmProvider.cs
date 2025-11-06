using ChatbotPlatform.Models;

namespace ChatbotPlatform.Interfaces;

/// <summary>
/// SSE 스트리밍을 지원하는 LLM Provider 인터페이스
/// </summary>
public interface IStreamingLlmProvider
{
    string ProviderName { get; }

    /// <summary>
    /// 스트리밍 방식으로 응답 생성
    /// </summary>
    IAsyncEnumerable<string> StreamResponseAsync(
        string prompt,
        string? context = null,
        List<ChatMessage>? history = null,
        ChatOptions? options = null);

    /// <summary>
    /// 일반 응답 생성 (스트리밍 없음)
    /// </summary>
    Task<string> GenerateResponseAsync(
        string prompt,
        string? context = null,
        List<ChatMessage>? history = null,
        ChatOptions? options = null);
}
