using ChatbotPlatform.Models;

namespace ChatbotPlatform.Services;

/// <summary>
/// 프로토타입용 Mock 챗봇 서비스 (실제 LLM 없이 테스트)
/// </summary>
public class MockChatService
{
    private readonly ILogger<MockChatService> _logger;

    public MockChatService(ILogger<MockChatService> logger)
    {
        _logger = logger;
    }

    public async IAsyncEnumerable<StreamEvent> StreamResponseAsync(
        ChatRequest request,
        string tenantDomain)
    {
        _logger.LogInformation("Processing question: {Question} for domain: {Domain}",
            request.Question, tenantDomain);

        // Start 이벤트
        yield return new StreamEvent
        {
            Type = "start",
            Content = new StreamStartEvent
            {
                RequestId = Guid.NewGuid().ToString(),
                Timestamp = DateTime.UtcNow
            }
        };

        // 질문에 따라 다른 응답 생성
        var response = GenerateMockResponse(request.Question, tenantDomain, request.Metadata);

        // 토큰 단위로 스트리밍 (한 글자씩)
        foreach (var token in response)
        {
            yield return new StreamEvent
            {
                Type = "token",
                Content = token.ToString()
            };

            // 실제 스트리밍처럼 약간의 딜레이
            await Task.Delay(30);
        }

        // Done 이벤트
        yield return new StreamEvent
        {
            Type = "done",
            Content = new StreamDoneEvent
            {
                RequestId = Guid.NewGuid().ToString(),
                Timestamp = DateTime.UtcNow,
                Metadata = new StreamMetadata
                {
                    Tokens = response.Length,
                    DurationMs = response.Length * 30,
                    LlmProvider = "mock"
                }
            }
        };
    }

    private string GenerateMockResponse(string question, string domain, ChatMetadata? metadata)
    {
        var lowerQuestion = question.ToLower();

        // 도메인별 응답
        if (domain == "convention")
        {
            if (lowerQuestion.Contains("일정"))
                return "컨벤션 일정은 다음과 같습니다:\n- 11월 1일 10:00: 개회식\n- 11월 1일 14:00: 세션 1\n- 11월 2일 09:00: 세션 2";

            if (lowerQuestion.Contains("장소") || lowerQuestion.Contains("위치"))
                return "행사 장소는 서울 코엑스 3층 컨벤션홀입니다.";

            if (lowerQuestion.Contains("정보") || lowerQuestion.Contains("내 정보"))
                return $"사용자 정보:\n- ID: {metadata?.User?.Id ?? "N/A"}\n- 역할: {metadata?.User?.Role ?? "N/A"}";
        }
        else if (domain == "hospital")
        {
            if (lowerQuestion.Contains("예약"))
                return "예약 정보: 2024년 11월 5일 14:00, 내과 진료";

            if (lowerQuestion.Contains("의사"))
                return "담당 의사: 김철수 교수 (내과 전문의)";
        }

        // 기본 응답
        return $"안녕하세요! '{question}'에 대한 답변입니다. 이것은 Mock 응답이며, 실제 LLM 연동 시 실제 답변으로 대체됩니다.";
    }
}
