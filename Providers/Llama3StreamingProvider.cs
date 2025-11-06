using ChatbotPlatform.Interfaces;
using ChatbotPlatform.Models;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace ChatbotPlatform.Providers;

/// <summary>
/// Ollama Llama3 Provider with SSE Streaming support
/// </summary>
public class Llama3StreamingProvider : IStreamingLlmProvider
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<Llama3StreamingProvider> _logger;
    private readonly string _baseUrl;
    private readonly string _model;

    public string ProviderName => "Llama3";

    public Llama3StreamingProvider(
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ILogger<Llama3StreamingProvider> logger)
    {
        _httpClient = httpClientFactory.CreateClient("Ollama");
        _logger = logger;

        var settings = configuration.GetSection("LlmSettings:Llama3");
        _baseUrl = settings["BaseUrl"] ?? "http://localhost:11434";
        _model = settings["Model"] ?? "llama3";
    }

    public async IAsyncEnumerable<string> StreamResponseAsync(
        string prompt,
        string? context = null,
        List<ChatMessage>? history = null,
        ChatOptions? options = null)
    {
        var systemPrompt = "You are a helpful AI assistant. Always respond in Korean.";
        var finalPrompt = BuildPromptWithContext(prompt, context);
        var messages = BuildMessages(systemPrompt, finalPrompt, history);

        var request = new
        {
            model = _model,
            messages,
            stream = true,
            options = new
            {
                temperature = options?.Temperature ?? 0.7,
                top_k = options?.TopK ?? 40
            }
        };

        HttpResponseMessage? response = null;
        Stream? stream = null;
        StreamReader? reader = null;

        try
        {
            var httpRequest = new HttpRequestMessage(HttpMethod.Post, $"{_baseUrl}/api/chat")
            {
                Content = JsonContent.Create(request)
            };

            response = await _httpClient.SendAsync(httpRequest, HttpCompletionOption.ResponseHeadersRead);
            response.EnsureSuccessStatusCode();

            stream = await response.Content.ReadAsStreamAsync();
            reader = new StreamReader(stream);

            while (!reader.EndOfStream)
            {
                var line = await reader.ReadLineAsync();
                if (string.IsNullOrWhiteSpace(line)) continue;

                JsonDocument? jsonDoc = null;
                try
                {
                    jsonDoc = JsonDocument.Parse(line);
                    var root = jsonDoc.RootElement;

                    // Ollama 응답 형식: {"message":{"role":"assistant","content":"토큰"},"done":false}
                    if (root.TryGetProperty("message", out var message) &&
                        message.TryGetProperty("content", out var content))
                    {
                        var token = content.GetString();
                        if (!string.IsNullOrEmpty(token))
                        {
                            yield return token;
                        }
                    }

                    // 완료 확인
                    if (root.TryGetProperty("done", out var done) && done.GetBoolean())
                    {
                        break;
                    }
                }
                finally
                {
                    jsonDoc?.Dispose();
                }
            }
        }
        finally
        {
            reader?.Dispose();
            stream?.Dispose();
            response?.Dispose();
        }
    }

    public async Task<string> GenerateResponseAsync(
        string prompt,
        string? context = null,
        List<ChatMessage>? history = null,
        ChatOptions? options = null)
    {
        var result = new StringBuilder();

        await foreach (var token in StreamResponseAsync(prompt, context, history, options))
        {
            result.Append(token);
        }

        return result.ToString();
    }

    private string BuildPromptWithContext(string prompt, string? context)
    {
        if (string.IsNullOrWhiteSpace(context))
        {
            return prompt;
        }

        return $@"Based on the following context, answer the user's question.

[Context]
{context}

---

User Question: {prompt}";
    }

    private List<object> BuildMessages(string systemPrompt, string userPrompt, List<ChatMessage>? history)
    {
        var messages = new List<object>
        {
            new { role = "system", content = systemPrompt }
        };

        if (history != null)
        {
            foreach (var message in history)
            {
                var role = message.Role.ToLower() switch
                {
                    "user" => "user",
                    "assistant" or "bot" => "assistant",
                    _ => "user"
                };

                messages.Add(new { role, content = message.Content });
            }
        }

        messages.Add(new { role = "user", content = userPrompt });

        return messages;
    }
}
