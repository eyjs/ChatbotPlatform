namespace ChatbotPlatform.Interfaces;

/// <summary>
/// 벡터 저장소 인터페이스
/// </summary>
public interface IVectorStore
{
    /// <summary>
    /// 단일 문서 추가
    /// </summary>
    Task<string> AddDocumentAsync(
        int tenantId,
        string content,
        float[] embedding,
        Dictionary<string, object>? metadata = null);

    /// <summary>
    /// 여러 문서 일괄 추가
    /// </summary>
    Task<List<string>> AddDocumentsAsync(
        List<VectorDocumentInput> documents);

    /// <summary>
    /// 유사도 검색
    /// </summary>
    Task<List<VectorSearchResult>> SearchAsync(
        float[] queryEmbedding,
        int tenantId,
        int topK = 5,
        Dictionary<string, object>? filter = null);

    /// <summary>
    /// 문서 삭제
    /// </summary>
    Task<bool> DeleteDocumentAsync(string documentId);

    /// <summary>
    /// 테넌트의 모든 문서 삭제
    /// </summary>
    Task<int> DeleteTenantDocumentsAsync(int tenantId);
}

public class VectorDocumentInput
{
    public int TenantId { get; set; }
    public string Content { get; set; } = string.Empty;
    public float[] Embedding { get; set; } = Array.Empty<float>();
    public Dictionary<string, object>? Metadata { get; set; }
}

public class VectorSearchResult
{
    public string Id { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public double Score { get; set; }
    public Dictionary<string, object>? Metadata { get; set; }
}
