using ChatbotPlatform.Interfaces;
using System.Security.Cryptography;
using System.Text;

namespace ChatbotPlatform.Services;

/// <summary>
/// 간단한 로컬 임베딩 서비스 (프로토타입용)
/// 실제 운영에서는 Ollama embeddings 또는 OpenAI embeddings 사용
/// </summary>
public class LocalEmbeddingService : IEmbeddingService
{
    private readonly ILogger<LocalEmbeddingService> _logger;
    private const int VectorDimensions = 384;

    public int Dimensions => VectorDimensions;

    public LocalEmbeddingService(ILogger<LocalEmbeddingService> logger)
    {
        _logger = logger;
    }

    public Task<float[]> GenerateEmbeddingAsync(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return Task.FromResult(new float[VectorDimensions]);
        }

        // 간단한 해시 기반 벡터 생성 (프로토타입용)
        // 실제로는 Ollama, OpenAI, 또는 로컬 ONNX 모델 사용
        var vector = new float[VectorDimensions];
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(text));

        // 해시를 벡터로 변환
        for (int i = 0; i < VectorDimensions; i++)
        {
            var index = i % hash.Length;
            vector[i] = (hash[index] / 255.0f) * 2 - 1; // -1 ~ 1 범위로 정규화
        }

        // 벡터 정규화 (L2 norm)
        var norm = Math.Sqrt(vector.Sum(v => v * v));
        if (norm > 0)
        {
            for (int i = 0; i < VectorDimensions; i++)
            {
                vector[i] /= (float)norm;
            }
        }

        _logger.LogDebug("Generated embedding for text (length: {Length})", text.Length);

        return Task.FromResult(vector);
    }
}
