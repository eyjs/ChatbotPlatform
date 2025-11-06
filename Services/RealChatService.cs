using ChatbotPlatform.Entities;
using ChatbotPlatform.Interfaces;
using ChatbotPlatform.Models;

namespace ChatbotPlatform.Services;

/// <summary>
/// 실제 LLM을 사용하는 챗봇 서비스 (Hybrid RAG 통합)
/// </summary>
public class RealChatService
{
    private readonly LlmProviderManager _providerManager;
    private readonly IHybridRagService? _hybridRagService;
    private readonly ILogger<RealChatService> _logger;

    public RealChatService(
        LlmProviderManager providerManager,
        IHybridRagService? hybridRagService,
        ILogger<RealChatService> logger)
    {
        _providerManager = providerManager;
        _hybridRagService = hybridRagService;
        _logger = logger;
    }

    public async IAsyncEnumerable<StreamEvent> StreamResponseAsync(
        ChatRequest request,
        Tenant tenant)
    {
        _logger.LogInformation(
            "Processing question: {Question} for tenant: {TenantName} (Domain: {Domain})",
            request.Question,
            tenant.Name,
            tenant.Domain);

        // Start 이벤트
        var requestId = Guid.NewGuid().ToString();
        var startTime = DateTime.UtcNow;

        yield return new StreamEvent
        {
            Type = "start",
            Content = new StreamStartEvent
            {
                RequestId = requestId,
                Timestamp = startTime
            }
        };

        var tokenCount = 0;
        var userId = request.Metadata?.User?.Id;

        // Hybrid RAG 사용 여부 확인
        if (_hybridRagService != null)
        {
            _logger.LogInformation("Using Hybrid RAG for question: {Question}, userId: {UserId}",
                request.Question, userId);

            // 1. Hybrid 검색 수행
            var searchResult = await _hybridRagService.SearchAsync(
                request.Question,
                tenant,
                userId,
                request.Options?.TopK ?? 5);

            // 2. 스트리밍 응답 생성
            var answerStream = _hybridRagService.GenerateAnswerStreamAsync(
                request.Question,
                searchResult,
                tenant,
                userId);

            await foreach (var token in answerStream)
            {
                tokenCount++;

                yield return new StreamEvent
                {
                    Type = "token",
                    Content = token
                };
            }
        }
        else
        {
            // Fallback: 기존 방식 (RAG 없이)
            _logger.LogWarning("HybridRagService not available, using fallback mode");

            var llmProvider = _providerManager.GetProvider(tenant);
            var context = BuildContext(request.Metadata);
            var systemPrompt = BuildSystemPrompt(tenant.Domain, request.Metadata);

            var tokenStream = llmProvider.StreamResponseAsync(
                request.Question,
                context,
                request.History,
                request.Options);

            await foreach (var token in tokenStream)
            {
                tokenCount++;

                yield return new StreamEvent
                {
                    Type = "token",
                    Content = token
                };
            }
        }

        // Done 이벤트
        var endTime = DateTime.UtcNow;
        var duration = (endTime - startTime).TotalMilliseconds;

        yield return new StreamEvent
        {
            Type = "done",
            Content = new StreamDoneEvent
            {
                RequestId = requestId,
                Timestamp = endTime,
                Metadata = new StreamMetadata
                {
                    Tokens = tokenCount,
                    DurationMs = (long)duration,
                    LlmProvider = _hybridRagService != null ? "HybridRAG" : "DirectLLM"
                }
            }
        };
    }

    private string? BuildContext(ChatMetadata? metadata)
    {
        if (metadata == null) return null;

        var contextParts = new List<string>();

        // 메타데이터에서 컨텍스트 정보 추출
        if (metadata.User != null)
        {
            contextParts.Add($"User ID: {metadata.User.Id}");
            contextParts.Add($"User Role: {metadata.User.Role}");

            if (metadata.User.CustomFields != null && metadata.User.CustomFields.Any())
            {
                contextParts.Add("User Custom Fields:");
                foreach (var field in metadata.User.CustomFields)
                {
                    contextParts.Add($"  - {field.Key}: {field.Value}");
                }
            }
        }

        if (metadata.ContextId.HasValue)
        {
            contextParts.Add($"Context ID: {metadata.ContextId.Value}");
        }

        if (metadata.Intents != null && metadata.Intents.Any())
        {
            contextParts.Add($"Intents: {string.Join(", ", metadata.Intents)}");
        }

        return contextParts.Any() ? string.Join("\n", contextParts) : null;
    }

    private string BuildSystemPrompt(string domain, ChatMetadata? metadata)
    {
        var prompts = new Dictionary<string, string>
        {
            ["convention"] = @"You are a helpful convention assistant.
Answer questions about the convention schedule, venue, speakers, and activities.
Always respond in Korean in a friendly and professional manner.",

            ["hospital"] = @"You are a medical assistant.
Help users with appointment information, doctor schedules, and general medical inquiries.
Always respond in Korean with accuracy and professionalism.",

            ["shopping"] = @"You are a customer service assistant for an online shopping mall.
Help customers with product information, orders, and shipping inquiries.
Always respond in Korean in a friendly and helpful manner."
        };

        if (prompts.TryGetValue(domain.ToLower(), out var prompt))
        {
            return prompt;
        }

        // 기본 프롬프트
        return "You are a helpful AI assistant. Always respond in Korean.";
    }
}
