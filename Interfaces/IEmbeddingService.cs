namespace ChatbotPlatform.Interfaces;

/// <summary>
/// 텍스트를 벡터로 변환하는 Embedding 서비스
/// </summary>
public interface IEmbeddingService
{
    /// <summary>
    /// 텍스트를 임베딩 벡터로 변환
    /// </summary>
    Task<float[]> GenerateEmbeddingAsync(string text);

    /// <summary>
    /// 벡터 차원 수
    /// </summary>
    int Dimensions { get; }
}
