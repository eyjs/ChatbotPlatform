using ChatbotPlatform.Entities;
using ChatbotPlatform.Models;

namespace ChatbotPlatform.Interfaces;

/// <summary>
/// 하이브리드 RAG 서비스 인터페이스 (Graph + Vector)
/// </summary>
public interface IHybridRagService
{
    /// <summary>
    /// 하이브리드 검색 (Graph + Vector 병렬)
    /// </summary>
    Task<HybridSearchResult> SearchAsync(
        string question,
        Tenant tenant,
        string? userId = null,
        int topK = 5);

    /// <summary>
    /// 컨텍스트 기반 응답 생성
    /// </summary>
    Task<string> GenerateAnswerAsync(
        string question,
        HybridSearchResult searchResult,
        Tenant tenant,
        string? userId = null);

    /// <summary>
    /// 스트리밍 응답 생성
    /// </summary>
    IAsyncEnumerable<string> GenerateAnswerStreamAsync(
        string question,
        HybridSearchResult searchResult,
        Tenant tenant,
        string? userId = null);
}
