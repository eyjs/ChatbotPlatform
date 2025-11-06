using ChatbotPlatform.Entities;
using ChatbotPlatform.Models;
using ChatbotPlatform.Services;
using Microsoft.AspNetCore.Mvc;
using System.Text;
using System.Text.Json;

namespace ChatbotPlatform.Controllers;

[ApiController]
[Route("v1/[controller]")]
public class ChatController : ControllerBase
{
    private readonly MockChatService _mockChatService;
    private readonly RealChatService _realChatService;
    private readonly ILogger<ChatController> _logger;
    private readonly IConfiguration _configuration;

    public ChatController(
        MockChatService mockChatService,
        RealChatService realChatService,
        ILogger<ChatController> logger,
        IConfiguration configuration)
    {
        _mockChatService = mockChatService;
        _realChatService = realChatService;
        _logger = logger;
        _configuration = configuration;
    }

    private bool IsRealMode => _configuration["ChatbotMode"] == "Real";

    /// <summary>
    /// SSE 스트리밍 챗봇 API
    /// </summary>
    /// <param name="request">챗봇 요청</param>
    /// <returns>Server-Sent Events 스트림</returns>
    [HttpPost("stream")]
    [Produces("text/event-stream")]
    [ProducesResponseType(200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(401)]
    [ProducesResponseType(403)]
    public async Task StreamChat([FromBody] ChatRequest request)
    {
        // Middleware에서 설정한 Tenant 정보 가져오기
        var tenant = HttpContext.Items["Tenant"] as Tenant;

        if (tenant == null)
        {
            Response.StatusCode = 401;
            await Response.WriteAsJsonAsync(new { error = "Unauthorized" });
            return;
        }

        // 요청 유효성 검사
        if (string.IsNullOrWhiteSpace(request.Question))
        {
            Response.StatusCode = 400;
            await Response.WriteAsJsonAsync(new { error = "Question is required" });
            return;
        }

        _logger.LogInformation(
            "Starting chat stream for tenant {TenantName}, question: {Question}",
            tenant.Name,
            request.Question);

        // SSE 헤더 설정
        Response.ContentType = "text/event-stream";
        Response.Headers.Append("Cache-Control", "no-cache");
        Response.Headers.Append("Connection", "keep-alive");
        Response.Headers.Append("X-Accel-Buffering", "no"); // Nginx 버퍼링 비활성화

        try
        {
            // 스트리밍 처리 (Mock 또는 Real 모드)
            var streamEvents = IsRealMode
                ? _realChatService.StreamResponseAsync(request, tenant)
                : _mockChatService.StreamResponseAsync(request, tenant.Domain);

            await foreach (var streamEvent in streamEvents)
            {
                var sseData = FormatSSE(streamEvent);
                await Response.WriteAsync(sseData, Encoding.UTF8);
                await Response.Body.FlushAsync();
            }

            // 종료 마커
            await Response.WriteAsync("data: [DONE]\n\n", Encoding.UTF8);
            await Response.Body.FlushAsync();

            _logger.LogInformation("Chat stream completed for tenant {TenantName}", tenant.Name);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during chat streaming for tenant {TenantName}", tenant.Name);

            var errorEvent = new StreamEvent
            {
                Type = "error",
                Content = new StreamErrorEvent
                {
                    Message = "An error occurred during streaming",
                    Details = ex.Message
                }
            };

            await Response.WriteAsync(FormatSSE(errorEvent), Encoding.UTF8);
            await Response.Body.FlushAsync();
        }
    }

    /// <summary>
    /// 테스트용 일반 POST 엔드포인트 (스트리밍 없음)
    /// </summary>
    [HttpPost("ask")]
    [ProducesResponseType(200)]
    public async Task<IActionResult> Ask([FromBody] ChatRequest request)
    {
        var tenant = HttpContext.Items["Tenant"] as Tenant;

        if (tenant == null)
        {
            return Unauthorized(new { error = "Unauthorized" });
        }

        if (string.IsNullOrWhiteSpace(request.Question))
        {
            return BadRequest(new { error = "Question is required" });
        }

        var responseText = new StringBuilder();

        var streamEvents = IsRealMode
            ? _realChatService.StreamResponseAsync(request, tenant)
            : _mockChatService.StreamResponseAsync(request, tenant.Domain);

        await foreach (var streamEvent in streamEvents)
        {
            if (streamEvent.Type == "token")
            {
                responseText.Append(streamEvent.Content?.ToString());
            }
        }

        return Ok(new
        {
            answer = responseText.ToString(),
            tenant = tenant.Name,
            domain = tenant.Domain,
            timestamp = DateTime.UtcNow
        });
    }

    private string FormatSSE(StreamEvent streamEvent)
    {
        var json = JsonSerializer.Serialize(streamEvent, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });

        return $"data: {json}\n\n";
    }
}
