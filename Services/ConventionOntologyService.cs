using ChatbotPlatform.Interfaces;
using ChatbotPlatform.Models;
using System.Text;
using System.Text.Json;

namespace ChatbotPlatform.Services;

/// <summary>
/// Convention 앱 데이터를 온톨로지 구조로 변환하는 서비스
/// </summary>
public class ConventionOntologyService
{
    private readonly IKnowledgeGraphStore _graphStore;
    private readonly IEmbeddingService _embeddingService;
    private readonly IVectorStore _vectorStore;
    private readonly ILogger<ConventionOntologyService> _logger;

    public ConventionOntologyService(
        IKnowledgeGraphStore graphStore,
        IEmbeddingService embeddingService,
        IVectorStore vectorStore,
        ILogger<ConventionOntologyService> logger)
    {
        _graphStore = graphStore;
        _embeddingService = embeddingService;
        _vectorStore = vectorStore;
        _logger = logger;
    }

    /// <summary>
    /// Convention 데이터를 Knowledge Graph + Vector Store로 인제스트
    /// </summary>
    public async Task<ConventionIngestionResult> IngestConventionDataAsync(
        int tenantId,
        ConventionDataPayload payload)
    {
        var result = new ConventionIngestionResult
        {
            TenantId = tenantId,
            ConventionId = payload.ConventionId,
            StartTime = DateTime.UtcNow
        };

        try
        {
            _logger.LogInformation(
                "Starting convention ingestion for tenant {TenantId}, convention {ConventionId}",
                tenantId,
                payload.ConventionId);

            // 1. Convention 엔티티 생성
            var conventionEntityId = $"convention_{payload.ConventionId}";
            var conventionEntity = await _graphStore.CreateEntityAsync(tenantId, new CreateEntityRequest
            {
                EntityType = "CONVENTION",
                EntityId = conventionEntityId,
                DisplayName = payload.Title,
                Properties = new Dictionary<string, object>
                {
                    ["conventionId"] = payload.ConventionId,
                    ["title"] = payload.Title,
                    ["startDate"] = payload.StartDate,
                    ["endDate"] = payload.EndDate,
                    ["location"] = payload.Location ?? "",
                    ["description"] = payload.Description ?? "",
                    ["guestCount"] = payload.Guests?.Count ?? 0
                }
            });

            result.EntitiesCreated++;

            // 2. Convention 정보를 Vector Store에 저장
            var conventionText = BuildConventionText(payload);
            var conventionEmbedding = await _embeddingService.GenerateEmbeddingAsync(conventionText);

            await _vectorStore.AddDocumentAsync(
                tenantId,
                conventionText,
                conventionEmbedding,
                new Dictionary<string, object>
                {
                    ["entityType"] = "CONVENTION",
                    ["entityId"] = conventionEntityId,
                    ["conventionId"] = payload.ConventionId,
                    ["category"] = "convention_info",
                    ["accessLevel"] = "public"
                });

            result.VectorsCreated++;

            // 3. Guests 인제스트
            if (payload.Guests != null)
            {
                foreach (var guest in payload.Guests)
                {
                    await IngestGuestAsync(tenantId, conventionEntityId, guest, result);
                }
            }

            // 4. Schedules 인제스트
            if (payload.Schedules != null)
            {
                foreach (var schedule in payload.Schedules)
                {
                    await IngestScheduleAsync(tenantId, conventionEntityId, schedule, result);
                }
            }

            // 5. Notices 인제스트
            if (payload.Notices != null)
            {
                foreach (var notice in payload.Notices)
                {
                    await IngestNoticeAsync(tenantId, conventionEntityId, notice, result);
                }
            }

            result.Success = true;
            result.EndTime = DateTime.UtcNow;
            result.Duration = (result.EndTime - result.StartTime).TotalSeconds;

            _logger.LogInformation(
                "Convention ingestion completed: {Entities} entities, {Relationships} relationships, {Vectors} vectors",
                result.EntitiesCreated,
                result.RelationshipsCreated,
                result.VectorsCreated);

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during convention ingestion");

            result.Success = false;
            result.ErrorMessage = ex.Message;
            result.EndTime = DateTime.UtcNow;

            return result;
        }
    }

    /// <summary>
    /// Guest 인제스트
    /// </summary>
    private async Task IngestGuestAsync(
        int tenantId,
        string conventionEntityId,
        GuestData guest,
        ConventionIngestionResult result)
    {
        var guestEntityId = $"guest_{guest.GuestId}";

        // Guest 엔티티 생성
        await _graphStore.CreateEntityAsync(tenantId, new CreateEntityRequest
        {
            EntityType = "GUEST",
            EntityId = guestEntityId,
            DisplayName = guest.Name,
            Properties = new Dictionary<string, object>
            {
                ["guestId"] = guest.GuestId,
                ["name"] = guest.Name,
                ["phone"] = guest.Phone ?? "",
                ["affiliation"] = guest.Affiliation ?? "",
                ["department"] = guest.Department ?? "",
                ["position"] = guest.Position ?? "",
                ["email"] = guest.Email ?? "",
                ["groupName"] = guest.GroupName ?? ""
            }
        });

        result.EntitiesCreated++;

        // Convention → Guest 관계
        await _graphStore.CreateRelationshipAsync(tenantId, new CreateRelationshipRequest
        {
            FromEntityId = conventionEntityId,
            ToEntityId = guestEntityId,
            RelationshipType = "HAS_GUEST"
        });

        result.RelationshipsCreated++;

        // Guest 정보를 Vector Store에 저장
        var guestText = BuildGuestText(guest);
        var embedding = await _embeddingService.GenerateEmbeddingAsync(guestText);

        await _vectorStore.AddDocumentAsync(
            tenantId,
            guestText,
            embedding,
            new Dictionary<string, object>
            {
                ["entityType"] = "GUEST",
                ["entityId"] = guestEntityId,
                ["guestId"] = guest.GuestId,
                ["category"] = "guest_info",
                ["accessLevel"] = "private",
                ["allowedUsers"] = new[] { guestEntityId } // 본인만 접근 가능
            });

        result.VectorsCreated++;

        // Guest의 속성(Attributes) 처리
        if (guest.Attributes != null && guest.Attributes.Any())
        {
            foreach (var attr in guest.Attributes)
            {
                // 속성을 Graph 노드로 생성하지 않고 메타데이터로만 저장
                var attrText = $"{guest.Name}의 {attr.Key}: {attr.Value}";
                var attrEmbedding = await _embeddingService.GenerateEmbeddingAsync(attrText);

                await _vectorStore.AddDocumentAsync(
                    tenantId,
                    attrText,
                    attrEmbedding,
                    new Dictionary<string, object>
                    {
                        ["entityType"] = "GUEST_ATTRIBUTE",
                        ["entityId"] = guestEntityId,
                        ["guestId"] = guest.GuestId,
                        ["attributeKey"] = attr.Key,
                        ["attributeValue"] = attr.Value,
                        ["category"] = "guest_attribute",
                        ["accessLevel"] = "private",
                        ["allowedUsers"] = new[] { guestEntityId }
                    });

                result.VectorsCreated++;
            }
        }
    }

    /// <summary>
    /// Schedule 인제스트
    /// </summary>
    private async Task IngestScheduleAsync(
        int tenantId,
        string conventionEntityId,
        ScheduleData schedule,
        ConventionIngestionResult result)
    {
        var scheduleEntityId = $"schedule_{schedule.ScheduleId}";

        // Schedule 엔티티 생성
        await _graphStore.CreateEntityAsync(tenantId, new CreateEntityRequest
        {
            EntityType = "SCHEDULE",
            EntityId = scheduleEntityId,
            DisplayName = schedule.Title,
            Properties = new Dictionary<string, object>
            {
                ["scheduleId"] = schedule.ScheduleId,
                ["title"] = schedule.Title,
                ["startTime"] = schedule.StartTime,
                ["endTime"] = schedule.EndTime,
                ["location"] = schedule.Location ?? "",
                ["description"] = schedule.Description ?? ""
            }
        });

        result.EntitiesCreated++;

        // Convention → Schedule 관계
        await _graphStore.CreateRelationshipAsync(tenantId, new CreateRelationshipRequest
        {
            FromEntityId = conventionEntityId,
            ToEntityId = scheduleEntityId,
            RelationshipType = "HAS_SCHEDULE"
        });

        result.RelationshipsCreated++;

        // Schedule을 Vector Store에 저장
        var scheduleText = BuildScheduleText(schedule);
        var embedding = await _embeddingService.GenerateEmbeddingAsync(scheduleText);

        await _vectorStore.AddDocumentAsync(
            tenantId,
            scheduleText,
            embedding,
            new Dictionary<string, object>
            {
                ["entityType"] = "SCHEDULE",
                ["entityId"] = scheduleEntityId,
                ["scheduleId"] = schedule.ScheduleId,
                ["category"] = "schedule",
                ["accessLevel"] = "public",
                ["startTime"] = schedule.StartTime,
                ["endTime"] = schedule.EndTime
            });

        result.VectorsCreated++;

        // Schedule과 Guest 간의 관계 (개인 일정)
        if (schedule.AssignedGuestIds != null)
        {
            foreach (var guestId in schedule.AssignedGuestIds)
            {
                var guestEntityId = $"guest_{guestId}";

                await _graphStore.CreateRelationshipAsync(tenantId, new CreateRelationshipRequest
                {
                    FromEntityId = guestEntityId,
                    ToEntityId = scheduleEntityId,
                    RelationshipType = "HAS_SCHEDULE"
                });

                result.RelationshipsCreated++;

                // 개인 일정을 별도 벡터로 저장 (개인화 검색용)
                var personalScheduleText = $"{schedule.Title} - 일정: {schedule.StartTime:yyyy-MM-dd HH:mm} ~ {schedule.EndTime:yyyy-MM-dd HH:mm}, 장소: {schedule.Location}";
                var personalEmbedding = await _embeddingService.GenerateEmbeddingAsync(personalScheduleText);

                await _vectorStore.AddDocumentAsync(
                    tenantId,
                    personalScheduleText,
                    personalEmbedding,
                    new Dictionary<string, object>
                    {
                        ["entityType"] = "PERSONAL_SCHEDULE",
                        ["entityId"] = scheduleEntityId,
                        ["guestId"] = guestId,
                        ["category"] = "personal_schedule",
                        ["accessLevel"] = "private",
                        ["allowedUsers"] = new[] { guestEntityId }
                    });

                result.VectorsCreated++;
            }
        }
    }

    /// <summary>
    /// Notice 인제스트
    /// </summary>
    private async Task IngestNoticeAsync(
        int tenantId,
        string conventionEntityId,
        NoticeData notice,
        ConventionIngestionResult result)
    {
        var noticeEntityId = $"notice_{notice.NoticeId}";

        // Notice 엔티티 생성
        await _graphStore.CreateEntityAsync(tenantId, new CreateEntityRequest
        {
            EntityType = "NOTICE",
            EntityId = noticeEntityId,
            DisplayName = notice.Title,
            Properties = new Dictionary<string, object>
            {
                ["noticeId"] = notice.NoticeId,
                ["title"] = notice.Title,
                ["content"] = notice.Content?.Substring(0, Math.Min(500, notice.Content.Length)) ?? "",
                ["category"] = notice.Category ?? "general",
                ["publishedAt"] = notice.PublishedAt
            }
        });

        result.EntitiesCreated++;

        // Convention → Notice 관계
        await _graphStore.CreateRelationshipAsync(tenantId, new CreateRelationshipRequest
        {
            FromEntityId = conventionEntityId,
            ToEntityId = noticeEntityId,
            RelationshipType = "HAS_NOTICE"
        });

        result.RelationshipsCreated++;

        // Notice를 Vector Store에 저장
        var noticeText = BuildNoticeText(notice);
        var embedding = await _embeddingService.GenerateEmbeddingAsync(noticeText);

        await _vectorStore.AddDocumentAsync(
            tenantId,
            noticeText,
            embedding,
            new Dictionary<string, object>
            {
                ["entityType"] = "NOTICE",
                ["entityId"] = noticeEntityId,
                ["noticeId"] = notice.NoticeId,
                ["category"] = notice.Category ?? "general",
                ["accessLevel"] = "public"
            });

        result.VectorsCreated++;
    }

    // ===== Text Building Methods =====

    private string BuildConventionText(ConventionDataPayload convention)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"행사명: {convention.Title}");
        sb.AppendLine($"기간: {convention.StartDate:yyyy-MM-dd} ~ {convention.EndDate:yyyy-MM-dd}");

        if (!string.IsNullOrEmpty(convention.Location))
        {
            sb.AppendLine($"장소: {convention.Location}");
        }

        if (!string.IsNullOrEmpty(convention.Description))
        {
            sb.AppendLine($"설명: {convention.Description}");
        }

        sb.AppendLine($"참석자 수: {convention.Guests?.Count ?? 0}명");

        return sb.ToString();
    }

    private string BuildGuestText(GuestData guest)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"참석자: {guest.Name}");

        if (!string.IsNullOrEmpty(guest.Phone))
        {
            sb.AppendLine($"연락처: {guest.Phone}");
        }

        if (!string.IsNullOrEmpty(guest.Affiliation))
        {
            sb.AppendLine($"소속: {guest.Affiliation}");
        }

        if (!string.IsNullOrEmpty(guest.Department))
        {
            sb.AppendLine($"부서: {guest.Department}");
        }

        if (!string.IsNullOrEmpty(guest.Position))
        {
            sb.AppendLine($"직책: {guest.Position}");
        }

        return sb.ToString();
    }

    private string BuildScheduleText(ScheduleData schedule)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"일정: {schedule.Title}");
        sb.AppendLine($"시작: {schedule.StartTime:yyyy-MM-dd HH:mm}");
        sb.AppendLine($"종료: {schedule.EndTime:yyyy-MM-dd HH:mm}");

        if (!string.IsNullOrEmpty(schedule.Location))
        {
            sb.AppendLine($"장소: {schedule.Location}");
        }

        if (!string.IsNullOrEmpty(schedule.Description))
        {
            sb.AppendLine($"설명: {schedule.Description}");
        }

        return sb.ToString();
    }

    private string BuildNoticeText(NoticeData notice)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"공지사항: {notice.Title}");
        sb.AppendLine($"카테고리: {notice.Category ?? "일반"}");
        sb.AppendLine($"작성일: {notice.PublishedAt:yyyy-MM-dd}");
        sb.AppendLine();
        sb.AppendLine(notice.Content ?? "");

        return sb.ToString();
    }
}

// ===== Data Models =====

public class ConventionDataPayload
{
    public int ConventionId { get; set; }
    public string Title { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public string? Location { get; set; }
    public string? Description { get; set; }
    public List<GuestData>? Guests { get; set; }
    public List<ScheduleData>? Schedules { get; set; }
    public List<NoticeData>? Notices { get; set; }
}

public class GuestData
{
    public int GuestId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? Affiliation { get; set; }
    public string? Department { get; set; }
    public string? Position { get; set; }
    public string? Email { get; set; }
    public string? GroupName { get; set; }
    public Dictionary<string, string>? Attributes { get; set; }
}

public class ScheduleData
{
    public int ScheduleId { get; set; }
    public string Title { get; set; } = string.Empty;
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public string? Location { get; set; }
    public string? Description { get; set; }
    public List<int>? AssignedGuestIds { get; set; }
}

public class NoticeData
{
    public int NoticeId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Content { get; set; }
    public string? Category { get; set; }
    public DateTime PublishedAt { get; set; }
}

public class ConventionIngestionResult
{
    public int TenantId { get; set; }
    public int ConventionId { get; set; }
    public bool Success { get; set; }
    public int EntitiesCreated { get; set; }
    public int RelationshipsCreated { get; set; }
    public int VectorsCreated { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public double Duration { get; set; }
    public string? ErrorMessage { get; set; }
}
