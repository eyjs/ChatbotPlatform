namespace ChatbotPlatform.Interfaces;

/// <summary>
/// 템플릿 기반 텍스트 렌더링 서비스
/// </summary>
public interface ITemplateRenderingService
{
    /// <summary>
    /// 단일 레코드를 템플릿으로 렌더링
    /// </summary>
    /// <param name="template">템플릿 문자열 (예: "참석자: {name}, 소속: {affiliation}")</param>
    /// <param name="record">데이터 레코드 (JSON object as Dictionary)</param>
    /// <returns>렌더링된 텍스트</returns>
    string Render(string template, Dictionary<string, object> record);

    /// <summary>
    /// 여러 레코드를 템플릿으로 렌더링
    /// </summary>
    /// <param name="template">템플릿 문자열</param>
    /// <param name="records">데이터 레코드 리스트</param>
    /// <returns>렌더링된 텍스트 리스트</returns>
    List<string> RenderBatch(string template, List<Dictionary<string, object>> records);

    /// <summary>
    /// 템플릿 유효성 검증
    /// </summary>
    /// <param name="template">템플릿 문자열</param>
    /// <param name="fields">필드 정의 리스트</param>
    /// <returns>유효성 검증 결과</returns>
    (bool IsValid, string? ErrorMessage) ValidateTemplate(string template, List<string> fields);
}
