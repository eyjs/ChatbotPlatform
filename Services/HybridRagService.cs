using ChatbotPlatform.Entities;
using ChatbotPlatform.Interfaces;
using ChatbotPlatform.Models;
using System.Text;
using System.Text.Json;

namespace ChatbotPlatform.Services;

/// <summary>
/// 하이브리드 RAG 서비스 (Knowledge Graph + Vector Store)
/// </summary>
public class HybridRagService : IHybridRagService
{
    private readonly IIntentClassifier _intentClassifier;
    private readonly IKnowledgeGraphStore _graphStore;
    private readonly IVectorStore _vectorStore;
    private readonly IEmbeddingService _embeddingService;
    private readonly LlmProviderManager _llmManager;
    private readonly ILogger<HybridRagService> _logger;

    public HybridRagService(
        IIntentClassifier intentClassifier,
        IKnowledgeGraphStore graphStore,
        IVectorStore vectorStore,
        IEmbeddingService embeddingService,
        LlmProviderManager llmManager,
        ILogger<HybridRagService> logger)
    {
        _intentClassifier = intentClassifier;
        _graphStore = graphStore;
        _vectorStore = vectorStore;
        _embeddingService = embeddingService;
        _llmManager = llmManager;
        _logger = logger;
    }

    public async Task<HybridSearchResult> SearchAsync(
        string question,
        Tenant tenant,
        string? userId = null,
        int topK = 5)
    {
        // 1. Intent 분류
        var intent = await _intentClassifier.ClassifyAsync(question, tenant, userId);
        _logger.LogInformation("Intent classified as {QueryType} (confidence: {Confidence})",
            intent.QueryType, intent.Confidence);

        var result = new HybridSearchResult
        {
            QueryType = intent.QueryType
        };

        // 2. 병렬 검색 (필요한 경우에만)
        var graphTask = ShouldSearchGraph(intent.QueryType)
            ? SearchGraphAsync(tenant.Id, userId, intent)
            : Task.FromResult<List<GraphNodeDto>?>(null);

        var vectorTask = ShouldSearchVector(intent.QueryType)
            ? SearchVectorAsync(question, tenant.Id, topK)
            : Task.FromResult<List<VectorSearchResult>?>(null);

        await Task.WhenAll(graphTask, vectorTask);

        result.GraphNodes = graphTask.Result;
        result.VectorResults = vectorTask.Result;

        // 3. Context 병합
        result.MergedContext = MergeContext(result.GraphNodes, result.VectorResults, intent.QueryType);

        _logger.LogInformation(
            "Search completed: {GraphNodes} graph nodes, {VectorResults} vector results",
            result.GraphNodes?.Count ?? 0,
            result.VectorResults?.Count ?? 0);

        return result;
    }

    public async Task<string> GenerateAnswerAsync(
        string question,
        HybridSearchResult searchResult,
        Tenant tenant,
        string? userId = null)
    {
        var llmProvider = _llmManager.GetProvider(tenant);

        var systemPrompt = BuildSystemPrompt(searchResult.QueryType, tenant, userId);
        var fullContext = $"{systemPrompt}\n\n{searchResult.MergedContext}";

        var response = await llmProvider.GenerateResponseAsync(
            prompt: question,
            context: fullContext);

        return response;
    }

    public async IAsyncEnumerable<string> GenerateAnswerStreamAsync(
        string question,
        HybridSearchResult searchResult,
        Tenant tenant,
        string? userId = null)
    {
        var llmProvider = _llmManager.GetProvider(tenant);

        var systemPrompt = BuildSystemPrompt(searchResult.QueryType, tenant, userId);
        var fullContext = $"{systemPrompt}\n\n{searchResult.MergedContext}";

        await foreach (var token in llmProvider.StreamResponseAsync(question, fullContext))
        {
            yield return token;
        }
    }

    // ====== Private Helper Methods ======

    private bool ShouldSearchGraph(QueryType queryType)
    {
        return queryType == QueryType.PersonalData ||
               queryType == QueryType.RelationalQuery ||
               queryType == QueryType.Hybrid;
    }

    private bool ShouldSearchVector(QueryType queryType)
    {
        return queryType == QueryType.DocumentSearch ||
               queryType == QueryType.Hybrid ||
               queryType == QueryType.General;
    }

    private async Task<List<GraphNodeDto>?> SearchGraphAsync(
        int tenantId,
        string? userId,
        IntentClassificationResult intent)
    {
        if (string.IsNullOrEmpty(userId))
        {
            _logger.LogWarning("Graph search requested but userId is null");
            return null;
        }

        try
        {
            var traversalResult = await _graphStore.GetUserContextAsync(tenantId, userId, maxDepth: 2);
            return traversalResult.Nodes;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during graph search for user {UserId}", userId);
            return null;
        }
    }

    private async Task<List<VectorSearchResult>?> SearchVectorAsync(
        string question,
        int tenantId,
        int topK)
    {
        try
        {
            var embedding = await _embeddingService.GenerateEmbeddingAsync(question);
            var results = await _vectorStore.SearchAsync(embedding, tenantId, topK);

            return results;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during vector search");
            return null;
        }
    }

    private string MergeContext(
        List<GraphNodeDto>? graphNodes,
        List<VectorSearchResult>? vectorResults,
        QueryType queryType)
    {
        var sb = new StringBuilder();

        // Graph 데이터 추가
        if (graphNodes != null && graphNodes.Any())
        {
            sb.AppendLine("=== User Context (Personal Data) ===");

            foreach (var node in graphNodes)
            {
                sb.AppendLine($"[{node.EntityType}] {node.DisplayName}");

                if (node.Properties.Any())
                {
                    var propsJson = JsonSerializer.Serialize(node.Properties, new JsonSerializerOptions
                    {
                        WriteIndented = true
                    });
                    sb.AppendLine(propsJson);
                }

                sb.AppendLine();
            }
        }

        // Vector 데이터 추가
        if (vectorResults != null && vectorResults.Any())
        {
            sb.AppendLine("=== Related Documents ===");

            foreach (var result in vectorResults)
            {
                sb.AppendLine($"[Score: {result.Score:F3}] {result.Content}");
                sb.AppendLine();
            }
        }

        if (sb.Length == 0)
        {
            return "No relevant context found.";
        }

        return sb.ToString();
    }

    private string BuildSystemPrompt(QueryType queryType, Tenant tenant, string? userId)
    {
        var basePrompt = $@"You are a helpful AI assistant for {tenant.Name}.
Answer questions based on the provided context.
Be accurate and concise.";

        switch (queryType)
        {
            case QueryType.PersonalData:
                return basePrompt + @"

You are answering a personal data question.
The context contains the user's personal information.
Provide specific answers based on the user's data.";

            case QueryType.RelationalQuery:
                return basePrompt + @"

You are answering a relational query.
The context shows entities related to the user.
Explain the relationships clearly.";

            case QueryType.DocumentSearch:
                return basePrompt + @"

You are answering based on company documents.
The context contains relevant policies, regulations, or manuals.
Cite the source if possible.";

            case QueryType.Hybrid:
                return basePrompt + @"

You are answering using both personal data and documents.
Combine information from the user's context and related documents.";

            default:
                return basePrompt;
        }
    }
}
