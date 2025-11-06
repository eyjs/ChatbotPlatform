using ChatbotPlatform.Interfaces;
using ChatbotPlatform.Models;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ChatbotPlatform.Services;

/// <summary>
/// 문서 파싱 서비스 구현
/// </summary>
public class DocumentParserService : IDocumentParserService
{
    private readonly ILogger<DocumentParserService> _logger;

    // 토큰 추정: 대략 4 characters = 1 token (한글은 더 많을 수 있음)
    private const int CHARS_PER_TOKEN = 4;

    public DocumentParserService(ILogger<DocumentParserService> logger)
    {
        _logger = logger;
    }

    public async Task<ParsedDocument> ParsePdfAsync(Stream pdfStream, string fileName)
    {
        _logger.LogInformation("Parsing PDF: {FileName}", fileName);

        // TODO: iText7 또는 PdfPium 라이브러리 사용
        // 현재는 placeholder 구현

        throw new NotImplementedException(
            "PDF parsing requires 'iText7' or 'PdfPium.NET' NuGet package. " +
            "Please run: dotnet add package iText7");

        // 향후 구현 예시:
        /*
        using var reader = new PdfReader(pdfStream);
        using var pdfDoc = new PdfDocument(reader);

        var pages = new List<DocumentPage>();
        var fullText = new StringBuilder();

        for (int i = 1; i <= pdfDoc.GetNumberOfPages(); i++)
        {
            var page = pdfDoc.GetPage(i);
            var strategy = new LocationTextExtractionStrategy();
            var pageText = PdfTextExtractor.GetTextFromPage(page, strategy);

            pages.Add(new DocumentPage
            {
                PageNumber = i,
                Content = pageText,
                TokenCount = EstimateTokens(pageText)
            });

            fullText.AppendLine(pageText);
        }

        return new ParsedDocument
        {
            FileName = fileName,
            Type = DocumentType.PDF,
            FullText = fullText.ToString(),
            Pages = pages,
            TotalPages = pages.Count,
            TotalTokens = EstimateTokens(fullText.ToString()),
            Metadata = new Dictionary<string, object>
            {
                ["source"] = "pdf",
                ["pageCount"] = pages.Count
            }
        };
        */
    }

    public async Task<ParsedDocument> ParseJsonAsync(Stream jsonStream, string fileName)
    {
        _logger.LogInformation("Parsing JSON: {FileName}", fileName);

        using var reader = new StreamReader(jsonStream);
        var jsonContent = await reader.ReadToEndAsync();

        try
        {
            // JSON을 파싱하여 구조화된 텍스트로 변환
            var jsonDoc = JsonDocument.Parse(jsonContent);
            var textBuilder = new StringBuilder();
            var metadata = new Dictionary<string, object>();

            // JSON을 readable 텍스트로 변환
            ConvertJsonToText(jsonDoc.RootElement, textBuilder, metadata, depth: 0);

            var fullText = textBuilder.ToString();

            return new ParsedDocument
            {
                FileName = fileName,
                Type = DocumentType.JSON,
                FullText = fullText,
                Pages = new List<DocumentPage>
                {
                    new DocumentPage
                    {
                        PageNumber = 1,
                        Content = fullText,
                        TokenCount = EstimateTokens(fullText)
                    }
                },
                TotalPages = 1,
                TotalTokens = EstimateTokens(fullText),
                Metadata = metadata
            };
        }
        catch (JsonException ex)
        {
            _logger.LogError(ex, "Failed to parse JSON file: {FileName}", fileName);
            throw new InvalidOperationException($"Invalid JSON format in file: {fileName}", ex);
        }
    }

    public List<TextChunk> ChunkText(string text, int maxTokens = 512, int overlap = 50)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return new List<TextChunk>();
        }

        var chunks = new List<TextChunk>();
        var maxChars = maxTokens * CHARS_PER_TOKEN;
        var overlapChars = overlap * CHARS_PER_TOKEN;

        // 문장 단위로 분할 (한국어 및 영어 지원)
        var sentences = SplitIntoSentences(text);

        var currentChunk = new StringBuilder();
        var currentStart = 0;
        var chunkIndex = 0;

        foreach (var sentence in sentences)
        {
            var potentialChunk = currentChunk.ToString() + " " + sentence;

            if (potentialChunk.Length > maxChars && currentChunk.Length > 0)
            {
                // 현재 청크 저장
                var chunkText = currentChunk.ToString().Trim();
                chunks.Add(new TextChunk
                {
                    Index = chunkIndex++,
                    Content = chunkText,
                    StartPosition = currentStart,
                    EndPosition = currentStart + chunkText.Length,
                    TokenCount = EstimateTokens(chunkText)
                });

                // Overlap 처리: 마지막 몇 문장을 다음 청크에 포함
                var overlapText = GetLastNChars(currentChunk.ToString(), overlapChars);
                currentChunk.Clear();
                currentChunk.Append(overlapText);
                currentStart += chunkText.Length - overlapText.Length;
            }

            currentChunk.Append(" ").Append(sentence);
        }

        // 마지막 청크 추가
        if (currentChunk.Length > 0)
        {
            var chunkText = currentChunk.ToString().Trim();
            chunks.Add(new TextChunk
            {
                Index = chunkIndex,
                Content = chunkText,
                StartPosition = currentStart,
                EndPosition = currentStart + chunkText.Length,
                TokenCount = EstimateTokens(chunkText)
            });
        }

        _logger.LogInformation("Text chunked into {Count} chunks (maxTokens: {MaxTokens}, overlap: {Overlap})",
            chunks.Count, maxTokens, overlap);

        return chunks;
    }

    public DocumentType GetDocumentType(string fileName)
    {
        var extension = Path.GetExtension(fileName).ToLowerInvariant();

        return extension switch
        {
            ".pdf" => DocumentType.PDF,
            ".json" => DocumentType.JSON,
            ".txt" => DocumentType.Text,
            _ => DocumentType.Unknown
        };
    }

    // ===== Private Helper Methods =====

    private void ConvertJsonToText(
        JsonElement element,
        StringBuilder textBuilder,
        Dictionary<string, object> metadata,
        int depth,
        string path = "")
    {
        const int MAX_DEPTH = 10; // 무한 재귀 방지

        if (depth > MAX_DEPTH)
        {
            textBuilder.AppendLine($"{new string(' ', depth * 2)}[Max depth reached]");
            return;
        }

        var indent = new string(' ', depth * 2);

        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    var currentPath = string.IsNullOrEmpty(path) ? property.Name : $"{path}.{property.Name}";

                    textBuilder.AppendLine($"{indent}{property.Name}:");
                    ConvertJsonToText(property.Value, textBuilder, metadata, depth + 1, currentPath);
                }
                break;

            case JsonValueKind.Array:
                int index = 0;
                foreach (var item in element.EnumerateArray())
                {
                    textBuilder.AppendLine($"{indent}[{index}]:");
                    ConvertJsonToText(item, textBuilder, metadata, depth + 1, $"{path}[{index}]");
                    index++;
                }
                break;

            case JsonValueKind.String:
                var stringValue = element.GetString() ?? "";
                textBuilder.AppendLine($"{indent}{stringValue}");

                // 메타데이터 수집 (최상위 레벨만)
                if (depth <= 2 && !string.IsNullOrEmpty(path))
                {
                    metadata[path] = stringValue;
                }
                break;

            case JsonValueKind.Number:
                var numberValue = element.GetDouble();
                textBuilder.AppendLine($"{indent}{numberValue}");

                if (depth <= 2 && !string.IsNullOrEmpty(path))
                {
                    metadata[path] = numberValue;
                }
                break;

            case JsonValueKind.True:
            case JsonValueKind.False:
                var boolValue = element.GetBoolean();
                textBuilder.AppendLine($"{indent}{boolValue}");

                if (depth <= 2 && !string.IsNullOrEmpty(path))
                {
                    metadata[path] = boolValue;
                }
                break;

            case JsonValueKind.Null:
                textBuilder.AppendLine($"{indent}null");
                break;
        }
    }

    private List<string> SplitIntoSentences(string text)
    {
        // 한국어 및 영어 문장 분할 패턴
        // 마침표(.), 물음표(?), 느낌표(!), 개행 등을 기준으로 분할
        var pattern = @"(?<=[.!?])\s+(?=[A-Z가-힣])|\n+";

        var sentences = Regex.Split(text, pattern)
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .ToList();

        return sentences;
    }

    private int EstimateTokens(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return 0;

        // 간단한 토큰 추정
        // 실제로는 tiktoken 라이브러리 사용 권장
        return text.Length / CHARS_PER_TOKEN;
    }

    private string GetLastNChars(string text, int n)
    {
        if (string.IsNullOrEmpty(text) || n <= 0)
            return string.Empty;

        if (text.Length <= n)
            return text;

        // 단어 경계를 찾아서 자르기
        var substring = text.Substring(text.Length - n);
        var firstSpaceIndex = substring.IndexOf(' ');

        if (firstSpaceIndex > 0)
        {
            return substring.Substring(firstSpaceIndex + 1);
        }

        return substring;
    }
}
