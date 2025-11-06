using ChatbotPlatform.Data;
using Microsoft.EntityFrameworkCore;

namespace ChatbotPlatform.Middleware;

public class ApiKeyAuthMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ApiKeyAuthMiddleware> _logger;

    public ApiKeyAuthMiddleware(RequestDelegate next, ILogger<ApiKeyAuthMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, ChatbotDbContext dbContext)
    {
        // Swagger 경로는 인증 스킵
        if (context.Request.Path.StartsWithSegments("/swagger"))
        {
            await _next(context);
            return;
        }

        // API 경로가 아니면 스킵
        if (!context.Request.Path.StartsWithSegments("/v1"))
        {
            await _next(context);
            return;
        }

        // X-API-Key 헤더 확인
        if (!context.Request.Headers.TryGetValue("X-API-Key", out var apiKeyValues))
        {
            _logger.LogWarning("Missing API Key in request");
            context.Response.StatusCode = 401;
            await context.Response.WriteAsJsonAsync(new { error = "Missing API Key" });
            return;
        }

        var apiKey = apiKeyValues.ToString();
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            _logger.LogWarning("Empty API Key in request");
            context.Response.StatusCode = 401;
            await context.Response.WriteAsJsonAsync(new { error = "Empty API Key" });
            return;
        }

        // Tenant 조회
        var tenant = await dbContext.Tenants
            .FirstOrDefaultAsync(t => t.ApiKey == apiKey);

        if (tenant == null || !tenant.IsActive)
        {
            _logger.LogWarning("Invalid or inactive API Key: {ApiKey}", apiKey);
            context.Response.StatusCode = 403;
            await context.Response.WriteAsJsonAsync(new { error = "Invalid or inactive API Key" });
            return;
        }

        _logger.LogInformation("Authenticated tenant: {TenantName} (ID: {TenantId})", tenant.Name, tenant.Id);

        // HttpContext에 tenant 정보 저장
        context.Items["Tenant"] = tenant;

        await _next(context);
    }
}
