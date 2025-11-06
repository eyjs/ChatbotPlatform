using ChatbotPlatform.Models;

namespace ChatbotPlatform.Interfaces;

/// <summary>
/// 문서 파싱 서비스 인터페이스
/// </summary>
public interface IDocumentParserService
{
    /// <summary>
    /// PDF 파일 파싱
    /// </summary>
    Task<ParsedDocument> ParsePdfAsync(Stream pdfStream, string fileName);

    /// <summary>
    /// JSON 파일 파싱
    /// </summary>
    Task<ParsedDocument> ParseJsonAsync(Stream jsonStream, string fileName);

    /// <summary>
    /// 텍스트를 청크로 분할
    /// </summary>
    List<TextChunk> ChunkText(string text, int maxTokens = 512, int overlap = 50);

    /// <summary>
    /// 파일 확장자로 파서 타입 결정
    /// </summary>
    DocumentType GetDocumentType(string fileName);
}

/// <summary>
/// 파싱된 문서
/// </summary>
public class ParsedDocument
{
    public string FileName { get; set; } = string.Empty;
    public DocumentType Type { get; set; }
    public string FullText { get; set; } = string.Empty;
    public List<DocumentPage> Pages { get; set; } = new();
    public Dictionary<string, object> Metadata { get; set; } = new();
    public int TotalPages { get; set; }
    public int TotalTokens { get; set; }
}

/// <summary>
/// 문서 페이지
/// </summary>
public class DocumentPage
{
    public int PageNumber { get; set; }
    public string Content { get; set; } = string.Empty;
    public int TokenCount { get; set; }
}

/// <summary>
/// 텍스트 청크
/// </summary>
public class TextChunk
{
    public int Index { get; set; }
    public string Content { get; set; } = string.Empty;
    public int StartPosition { get; set; }
    public int EndPosition { get; set; }
    public int TokenCount { get; set; }
    public int? PageNumber { get; set; }
}

/// <summary>
/// 문서 타입
/// </summary>
public enum DocumentType
{
    PDF,
    JSON,
    Text,
    Unknown
}
