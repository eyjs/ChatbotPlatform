using ChatbotPlatform.Interfaces;
using System.Text.RegularExpressions;

namespace ChatbotPlatform.Services;

/// <summary>
/// 템플릿 기반 텍스트 렌더링 서비스 구현
/// </summary>
public class TemplateRenderingService : ITemplateRenderingService
{
    private readonly ILogger<TemplateRenderingService> _logger;
    private static readonly Regex PlaceholderPattern = new Regex(@"\{(\w+)\}", RegexOptions.Compiled);

    public TemplateRenderingService(ILogger<TemplateRenderingService> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// 단일 레코드를 템플릿으로 렌더링
    /// </summary>
    public string Render(string template, Dictionary<string, object> record)
    {
        if (string.IsNullOrWhiteSpace(template))
        {
            _logger.LogWarning("Empty template provided");
            return string.Empty;
        }

        if (record == null || !record.Any())
        {
            _logger.LogWarning("Empty record provided");
            return template;
        }

        var result = PlaceholderPattern.Replace(template, match =>
        {
            var fieldName = match.Groups[1].Value;

            // Case-insensitive field lookup
            var key = record.Keys.FirstOrDefault(k =>
                k.Equals(fieldName, StringComparison.OrdinalIgnoreCase));

            if (key != null && record[key] != null)
            {
                return record[key].ToString() ?? string.Empty;
            }

            _logger.LogDebug("Field '{FieldName}' not found in record, keeping placeholder", fieldName);
            return match.Value; // 필드가 없으면 플레이스홀더 유지
        });

        return result;
    }

    /// <summary>
    /// 여러 레코드를 템플릿으로 렌더링
    /// </summary>
    public List<string> RenderBatch(string template, List<Dictionary<string, object>> records)
    {
        if (records == null || !records.Any())
        {
            _logger.LogWarning("Empty records list provided");
            return new List<string>();
        }

        var results = new List<string>();

        foreach (var record in records)
        {
            try
            {
                var rendered = Render(template, record);
                results.Add(rendered);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to render record: {Record}", record);
                // Continue processing other records
                results.Add($"[Rendering Error: {ex.Message}]");
            }
        }

        _logger.LogInformation("Rendered {Count} records with template", results.Count);
        return results;
    }

    /// <summary>
    /// 템플릿 유효성 검증
    /// </summary>
    public (bool IsValid, string? ErrorMessage) ValidateTemplate(string template, List<string> fields)
    {
        if (string.IsNullOrWhiteSpace(template))
        {
            return (false, "Template cannot be empty");
        }

        if (fields == null || !fields.Any())
        {
            return (false, "Fields list cannot be empty");
        }

        // 템플릿에서 사용된 모든 플레이스홀더 추출
        var matches = PlaceholderPattern.Matches(template);
        var placeholders = matches.Select(m => m.Groups[1].Value).Distinct().ToList();

        if (!placeholders.Any())
        {
            return (true, null); // 플레이스홀더가 없는 것은 유효 (정적 텍스트)
        }

        // 필드 이름을 소문자로 정규화
        var normalizedFields = fields.Select(f => f.ToLowerInvariant()).ToHashSet();

        // 템플릿의 플레이스홀더가 모두 필드에 존재하는지 확인
        var invalidPlaceholders = placeholders
            .Where(p => !normalizedFields.Contains(p.ToLowerInvariant()))
            .ToList();

        if (invalidPlaceholders.Any())
        {
            return (false, $"Invalid placeholders: {string.Join(", ", invalidPlaceholders)}");
        }

        return (true, null);
    }

    /// <summary>
    /// 템플릿에서 사용된 필드 목록 추출 (유틸리티 메서드)
    /// </summary>
    public List<string> ExtractPlaceholders(string template)
    {
        if (string.IsNullOrWhiteSpace(template))
        {
            return new List<string>();
        }

        var matches = PlaceholderPattern.Matches(template);
        return matches.Select(m => m.Groups[1].Value).Distinct().ToList();
    }
}
