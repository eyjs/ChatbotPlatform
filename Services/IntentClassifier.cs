using ChatbotPlatform.Entities;
using ChatbotPlatform.Interfaces;
using ChatbotPlatform.Models;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ChatbotPlatform.Services;

/// <summary>
/// LLM 기반 Intent 분류 서비스
/// </summary>
public class IntentClassifier : IIntentClassifier
{
    private readonly LlmProviderManager _llmManager;
    private readonly ILogger<IntentClassifier> _logger;

    // 개인화 질문 키워드 패턴
    private static readonly string[] PersonalKeywords = new[]
    {
        "내", "나의", "나", "my", "mine", "제", "저의", "우리"
    };

    // 관계형 질문 키워드 패턴
    private static readonly string[] RelationalKeywords = new[]
    {
        "고객", "담당", "팀", "부서", "관리", "소속", "계약"
    };

    // 문서 검색 키워드 패턴
    private static readonly string[] DocumentKeywords = new[]
    {
        "규정", "규약", "정책", "매뉴얼", "가이드", "절차", "방법", "어떻게"
    };

    public IntentClassifier(LlmProviderManager llmManager, ILogger<IntentClassifier> logger)
    {
        _llmManager = llmManager;
        _logger = logger;
    }

    public async Task<IntentClassificationResult> ClassifyAsync(string question, Tenant tenant, string? userId = null)
    {
        // 1. 빠른 패턴 기반 분류 (LLM 호출 전 최적화)
        var quickClassification = QuickClassify(question, userId);
        if (quickClassification != null)
        {
            _logger.LogDebug("Quick classification: {Type}", quickClassification.QueryType);
            return quickClassification;
        }

        // 2. LLM 기반 정밀 분류
        try
        {
            var llmResult = await ClassifyWithLlmAsync(question, tenant, userId);
            _logger.LogInformation("LLM classification: {Type} (confidence: {Confidence})",
                llmResult.QueryType, llmResult.Confidence);
            return llmResult;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during LLM classification, falling back to General");
            return new IntentClassificationResult
            {
                QueryType = QueryType.General,
                Confidence = 0.5,
                Reasoning = "Fallback due to classification error"
            };
        }
    }

    /// <summary>
    /// 빠른 패턴 기반 분류 (휴리스틱)
    /// </summary>
    private IntentClassificationResult? QuickClassify(string question, string? userId)
    {
        var lower = question.ToLowerInvariant();

        // "내"로 시작하는 개인화 질문
        if (PersonalKeywords.Any(k => lower.Contains(k)))
        {
            // "내 월급", "내 수수료" 등
            if (lower.Contains("월급") || lower.Contains("급여") || lower.Contains("수수료") ||
                lower.Contains("일정") || lower.Contains("스케줄"))
            {
                return new IntentClassificationResult
                {
                    QueryType = QueryType.PersonalData,
                    Confidence = 0.9,
                    ExtractedUserId = userId,
                    Reasoning = "Personal keyword detected with specific data request"
                };
            }

            // "내 고객", "내 담당" 등
            if (RelationalKeywords.Any(k => lower.Contains(k)))
            {
                return new IntentClassificationResult
                {
                    QueryType = QueryType.RelationalQuery,
                    Confidence = 0.85,
                    ExtractedUserId = userId,
                    Reasoning = "Personal + relational keywords detected"
                };
            }
        }

        // 문서 검색 패턴
        if (DocumentKeywords.Any(k => lower.Contains(k)))
        {
            return new IntentClassificationResult
            {
                QueryType = QueryType.DocumentSearch,
                Confidence = 0.8,
                Reasoning = "Document search keywords detected"
            };
        }

        return null; // LLM 분류로 넘김
    }

    /// <summary>
    /// LLM 기반 정밀 분류
    /// </summary>
    private async Task<IntentClassificationResult> ClassifyWithLlmAsync(string question, Tenant tenant, string? userId)
    {
        var systemPrompt = @"You are an intent classifier for a multi-tenant chatbot platform.
Classify user questions into one of these categories:

1. PersonalData: Questions about user's own data (salary, commission, schedule, etc.)
   Examples: ""내 월급 얼마야?"", ""내 수수료는?"", ""내 일정 뭐야?""

2. RelationalQuery: Questions about entities related to the user (customers, contracts, team members)
   Examples: ""내가 담당하는 고객은?"", ""내 팀원 누구야?"", ""내 계약 중 만료되는거?""

3. DocumentSearch: Questions about policies, regulations, manuals
   Examples: ""수수료 규정이 뭐야?"", ""휴가 신청 방법은?"", ""A보험사 정책은?""

4. Hybrid: Questions needing both graph data and documents
   Examples: ""내 수수료 계산 방식은?"", ""내가 해야되는 업무 절차는?""

5. General: Casual conversation or general questions
   Examples: ""안녕?"", ""날씨 어때?"", ""고마워""

Respond ONLY with valid JSON in this exact format:
{
  ""queryType"": ""PersonalData"",
  ""confidence"": 0.95,
  ""extractedUserId"": ""user_id_if_detected"",
  ""extractedEntities"": [""entity1"", ""entity2""],
  ""reasoning"": ""Brief explanation""
}";

        var userPrompt = $@"Classify this question: ""{question}""
{(userId != null ? $"User ID: {userId}" : "")}";

        var llmProvider = _llmManager.GetProvider(tenant);

        // System prompt를 context로 전달
        var response = await llmProvider.GenerateResponseAsync(
            prompt: userPrompt,
            context: systemPrompt);

        // JSON 파싱
        try
        {
            // LLM 응답에서 JSON 부분만 추출 (마크다운 코드 블록 제거)
            var jsonMatch = Regex.Match(response, @"\{[\s\S]*\}", RegexOptions.Multiline);
            if (!jsonMatch.Success)
            {
                throw new JsonException("No JSON found in LLM response");
            }

            var jsonResponse = jsonMatch.Value;
            var classification = JsonSerializer.Deserialize<IntentClassificationResult>(jsonResponse, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            if (classification == null)
            {
                throw new JsonException("Failed to deserialize classification result");
            }

            return classification;
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Failed to parse LLM classification response: {Response}", response);

            // Fallback: 패턴 기반 분류
            return new IntentClassificationResult
            {
                QueryType = QueryType.General,
                Confidence = 0.5,
                Reasoning = "LLM response parsing failed"
            };
        }
    }
}
