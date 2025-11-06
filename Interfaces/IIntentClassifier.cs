using ChatbotPlatform.Entities;
using ChatbotPlatform.Models;

namespace ChatbotPlatform.Interfaces;

/// <summary>
/// Intent 분류 서비스 인터페이스
/// </summary>
public interface IIntentClassifier
{
    /// <summary>
    /// 질문 유형 분류
    /// </summary>
    Task<IntentClassificationResult> ClassifyAsync(string question, Tenant tenant, string? userId = null);
}
