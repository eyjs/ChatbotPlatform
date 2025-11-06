using ChatbotPlatform.Entities;
using ChatbotPlatform.Interfaces;

namespace ChatbotPlatform.Services;

/// <summary>
/// 테넌트별 LLM Provider 관리
/// </summary>
public class LlmProviderManager
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<LlmProviderManager> _logger;

    public LlmProviderManager(
        IServiceProvider serviceProvider,
        ILogger<LlmProviderManager> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    /// <summary>
    /// 테넌트 설정에 따라 적절한 LLM Provider 반환
    /// </summary>
    public IStreamingLlmProvider GetProvider(Tenant tenant)
    {
        _logger.LogInformation(
            "Getting LLM provider '{Provider}' for tenant {TenantName}",
            tenant.LlmProvider,
            tenant.Name);

        return tenant.LlmProvider.ToLower() switch
        {
            "llama3" => _serviceProvider.GetRequiredService<Providers.Llama3StreamingProvider>(),
            // "gemini" => _serviceProvider.GetRequiredService<GeminiStreamingProvider>(),
            // "openai" => _serviceProvider.GetRequiredService<OpenAIStreamingProvider>(),
            _ => throw new InvalidOperationException($"Unsupported LLM provider: {tenant.LlmProvider}")
        };
    }
}
