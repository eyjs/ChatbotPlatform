# Convention 챗봇 시나리오 구현 가이드

## 시나리오

**"OOO 주식회사의 10개의 챗봇 서비스 중 '행사 전용' 챗봇을 통해 '행사시스템'의 유저가 개인화 질문을 했을 때 답변하는 RAG 시스템"**

---

## 아키텍처 개요

```
┌─────────────────────────────────────────────────────────────┐
│              OOO 주식회사 (Tenant)                           │
│              API Key: tenant_ooo_company_key_12345           │
└─────────────┬───────────────────────────────────────────────┘
              │
              ├─> Chatbot 1: "고객지원 챗봇"
              ├─> Chatbot 2: "인사 챗봇"
              ├─> Chatbot 3: "행사 전용 챗봇" ★ (이 가이드의 대상)
              ├─> Chatbot 4-10: 기타 챗봇들
              │
              │
┌─────────────▼───────────────────────────────────────────────┐
│        행사 전용 챗봇 (Convention Chatbot)                    │
│                                                              │
│  데이터 소스:                                                 │
│    - Convention 앱 (행사시스템)                              │
│       └─> Conventions, Guests, Schedules, Notices           │
│    - 업로드된 문서 (PDF, JSON)                                │
│       └─> 행사 안내문, 규정, 매뉴얼                           │
│                                                              │
│  검색 방식:                                                   │
│    - Knowledge Graph (온톨로지)                              │
│       └─> Convention → Guest → Schedule                      │
│    - Vector Store (임베딩 검색)                               │
│       └─> 의미 기반 문서 검색                                 │
│                                                              │
│  개인화 질문 예시:                                            │
│    - "내 일정 뭐야?"        → Guest 중심 Graph 탐색           │
│    - "내 정보 알려줘"       → Guest Personal Data             │
│    - "오늘 행사 일정은?"    → Vector 검색 + Context           │
│    - "숙소 체크인 방법은?"  → 문서 Vector 검색                │
└──────────────────────────────────────────────────────────────┘
```

---

## 구현 단계

### Step 1: Tenant 등록 (OOO 주식회사)

ChatbotPlatform 데이터베이스에 테넌트를 등록합니다.

```sql
-- SQL Server
INSERT INTO Tenants (Name, Domain, ApiKey, CreatedAt, IsActive, SettingsJson, MetadataSchemaJson, LlmProvider, RequestsPerMinute, MaxTokensPerDay)
VALUES (
    'OOO 주식회사',
    'ooo_company',
    'tenant_ooo_company_key_12345',
    GETDATE(),
    1,
    '{"defaultLanguage":"ko","defaultTemperature":0.7}',
    '{"domain":"convention"}',
    'llama3',
    120,
    1000000
);
```

또는 Admin API (추후 구현):

```http
POST /api/admin/tenants
Content-Type: application/json
X-Admin-Key: admin_master_key

{
  "name": "OOO 주식회사",
  "domain": "ooo_company",
  "llmProvider": "llama3",
  "requestsPerMinute": 120,
  "maxTokensPerDay": 1000000
}
```

**응답:**
```json
{
  "tenantId": 1,
  "apiKey": "tenant_ooo_company_key_12345",
  "message": "Tenant created successfully"
}
```

---

### Step 2: Convention 데이터 인제스트

Convention 앱의 데이터를 ChatbotPlatform으로 가져옵니다.

#### 2-1. Convention 전체 인제스트

```http
POST http://localhost:5101/api/convention-ingestion/ingest
X-API-Key: tenant_ooo_company_key_12345
Content-Type: application/json

{
  "conventionId": 42,
  "title": "2024 해외 워크샵",
  "startDate": "2024-11-10T00:00:00Z",
  "endDate": "2024-11-13T00:00:00Z",
  "location": "제주도 롯데호텔",
  "description": "연말 해외 워크샵 프로그램",
  "guests": [
    {
      "guestId": 101,
      "name": "홍길동",
      "phone": "010-1234-5678",
      "affiliation": "OOO 주식회사",
      "department": "개발팀",
      "position": "팀장",
      "email": "hong@ooo.com",
      "groupName": "A그룹",
      "attributes": {
        "room": "1203호",
        "meal": "채식",
        "special": "휠체어 필요"
      }
    },
    {
      "guestId": 102,
      "name": "김철수",
      "phone": "010-2345-6789",
      "affiliation": "OOO 주식회사",
      "department": "영업팀",
      "position": "대리",
      "groupName": "B그룹"
    }
  ],
  "schedules": [
    {
      "scheduleId": 201,
      "title": "조식",
      "startTime": "2024-11-10T07:30:00Z",
      "endTime": "2024-11-10T09:00:00Z",
      "location": "호텔 레스토랑",
      "description": "뷔페식 조식",
      "assignedGuestIds": [101, 102]
    },
    {
      "scheduleId": 202,
      "title": "팀 빌딩 워크샵",
      "startTime": "2024-11-10T10:00:00Z",
      "endTime": "2024-11-10T12:00:00Z",
      "location": "컨퍼런스홀 A",
      "description": "팀 협업 강화 프로그램",
      "assignedGuestIds": [101]
    }
  ],
  "notices": [
    {
      "noticeId": 301,
      "title": "체크인 안내",
      "content": "호텔 체크인은 15:00부터 가능합니다. 프론트에서 명찰을 수령하세요.",
      "category": "안내",
      "publishedAt": "2024-11-01T00:00:00Z"
    }
  ]
}
```

**응답:**
```json
{
  "tenantId": 1,
  "conventionId": 42,
  "success": true,
  "entitiesCreated": 8,
  "relationshipsCreated": 12,
  "vectorsCreated": 15,
  "startTime": "2024-11-02T10:00:00Z",
  "endTime": "2024-11-02T10:01:23Z",
  "duration": 83.5,
  "errorMessage": null
}
```

#### 생성되는 온톨로지 구조:

```
Convention: "2024 해외 워크샵" (convention_42)
  │
  ├─> Guest: "홍길동" (guest_101)
  │     ├─> Attribute: room=1203호
  │     ├─> Attribute: meal=채식
  │     ├─> Schedule: "조식" (HAS_SCHEDULE)
  │     └─> Schedule: "팀 빌딩 워크샵" (HAS_SCHEDULE)
  │
  ├─> Guest: "김철수" (guest_102)
  │     └─> Schedule: "조식" (HAS_SCHEDULE)
  │
  ├─> Schedule: "조식" (schedule_201)
  ├─> Schedule: "팀 빌딩 워크샵" (schedule_202)
  │
  └─> Notice: "체크인 안내" (notice_301)
```

#### Vector Store에 저장되는 데이터:

1. **Convention 정보**
```
Content: "행사명: 2024 해외 워크샵\n기간: 2024-11-10 ~ 2024-11-13\n장소: 제주도 롯데호텔\n..."
Metadata: {
  "entityType": "CONVENTION",
  "conventionId": 42,
  "accessLevel": "public"
}
```

2. **Guest 정보 (개인화)**
```
Content: "참석자: 홍길동\n연락처: 010-1234-5678\n소속: OOO 주식회사\n부서: 개발팀..."
Metadata: {
  "entityType": "GUEST",
  "guestId": 101,
  "accessLevel": "private",
  "allowedUsers": ["guest_101"]  ← 본인만 접근 가능
}
```

3. **Schedule 정보 (공개)**
```
Content: "일정: 조식\n시작: 2024-11-10 07:30\n종료: 2024-11-10 09:00\n장소: 호텔 레스토랑"
Metadata: {
  "entityType": "SCHEDULE",
  "scheduleId": 201,
  "accessLevel": "public"
}
```

4. **Personal Schedule (개인화)**
```
Content: "조식 - 일정: 2024-11-10 07:30 ~ 09:00, 장소: 호텔 레스토랑"
Metadata: {
  "entityType": "PERSONAL_SCHEDULE",
  "guestId": 101,
  "accessLevel": "private",
  "allowedUsers": ["guest_101"]  ← 본인만 접근 가능
}
```

---

### Step 3: 문서 업로드 (PDF, JSON)

행사 안내 문서를 업로드합니다.

```http
POST http://localhost:5101/api/documents/upload
X-API-Key: tenant_ooo_company_key_12345
Content-Type: multipart/form-data

--boundary
Content-Disposition: form-data; name="file"; filename="행사_안내문.pdf"
Content-Type: application/pdf

[PDF 파일 바이너리]

--boundary
Content-Disposition: form-data; name="category"

행사안내

--boundary
Content-Disposition: form-data; name="accessLevel"

public

--boundary
Content-Disposition: form-data; name="maxChunkTokens"

512

--boundary--
```

**응답:**
```json
{
  "success": true,
  "documentId": "doc_a1b2c3d4e5f6",
  "fileName": "행사_안내문.pdf",
  "totalPages": 5,
  "totalTokens": 2500,
  "chunkCount": 10,
  "vectorCount": 10,
  "message": "Document '행사_안내문.pdf' successfully uploaded and indexed"
}
```

---

### Step 4: 개인화 질문 (Personalized Query)

이제 Guest(홍길동)가 질문할 수 있습니다.

#### 4-1. 개인 일정 질문

```http
POST http://localhost:5101/v1/chat/stream
X-API-Key: tenant_ooo_company_key_12345
Content-Type: application/json

{
  "question": "내 일정 뭐야?",
  "metadata": {
    "domain": "convention",
    "context_id": 42,
    "user": {
      "id": "guest_101",
      "role": "guest",
      "custom_fields": {
        "guest_id": 101,
        "name": "홍길동"
      }
    },
    "intents": ["personal_schedule"]
  }
}
```

**처리 과정:**

1. **Intent 분류**
   - IntentClassifier: "personal_schedule" → QueryType.PersonalData

2. **Knowledge Graph 탐색**
   - BFS 탐색: `guest_101` → HAS_SCHEDULE → schedules
   - 결과: schedule_201 (조식), schedule_202 (팀 빌딩 워크샵)

3. **Vector 검색 (필터링)**
   ```json
   {
     "filter": {
       "tenantId": 1,
       "entityType": "PERSONAL_SCHEDULE",
       "allowedUsers": { "contains": "guest_101" }
     }
   }
   ```

4. **Context 병합**
   ```
   === User Context (Personal Data) ===
   [GUEST] 홍길동
   { "name": "홍길동", "department": "개발팀", ... }

   [SCHEDULE] 조식
   { "title": "조식", "startTime": "2024-11-10 07:30", ... }

   [SCHEDULE] 팀 빌딩 워크샵
   { "title": "팀 빌딩 워크샵", "startTime": "2024-11-10 10:00", ... }

   === Related Documents ===
   [Score: 0.92] 조식 - 일정: 2024-11-10 07:30 ~ 09:00, 장소: 호텔 레스토랑
   [Score: 0.88] 팀 빌딩 워크샵 - 일정: 2024-11-10 10:00 ~ 12:00, 장소: 컨퍼런스홀 A
   ```

5. **LLM 응답 생성 (SSE Stream)**

**응답 (SSE Stream):**
```
data: {"type":"start","content":{"requestId":"req_123","timestamp":"2024-11-02T10:30:00Z"}}

data: {"type":"token","content":"홍"}
data: {"type":"token","content":"길"}
data: {"type":"token","content":"동"}
data: {"type":"token","content":"님"}
data: {"type":"token","content":"의"}
data: {"type":"token","content":" 일"}
data: {"type":"token","content":"정"}
data: {"type":"token","content":"은"}
data: {"type":"token","content":" 다"}
data: {"type":"token","content":"음"}
data: {"type":"token","content":"과"}
data: {"type":"token","content":" 같"}
data: {"type":"token","content":"습"}
data: {"type":"token","content":"니"}
data: {"type":"token","content":"다"}
data: {"type":"token","content":":\n\n"}

data: {"type":"token","content":"1"}
data: {"type":"token","content":". "}
data: {"type":"token","content":"**"}
data: {"type":"token","content":"조"}
data: {"type":"token","content":"식"}
data: {"type":"token","content":"**\n"}
data: {"type":"token","content":"   "}
data: {"type":"token","content":"- "}
data: {"type":"token","content":"시"}
data: {"type":"token","content":"간"}
data: {"type":"token","content":": "}
data: {"type":"token","content":"11"}
data: {"type":"token","content":"월"}
data: {"type":"token","content":" 10"}
data: {"type":"token","content":"일"}
data: {"type":"token","content":" 07"}
data: {"type":"token","content":":30"}
data: {"type":"token","content":" ~ "}
data: {"type":"token","content":"09"}
data: {"type":"token","content":":00\n"}
data: {"type":"token","content":"   "}
data: {"type":"token","content":"- "}
data: {"type":"token","content":"장"}
data: {"type":"token","content":"소"}
data: {"type":"token","content":": "}
data: {"type":"token","content":"호"}
data: {"type":"token","content":"텔"}
data: {"type":"token","content":" 레"}
data: {"type":"token","content":"스"}
data: {"type":"token","content":"토"}
data: {"type":"token","content":"랑\n\n"}

data: {"type":"token","content":"2"}
data: {"type":"token","content":". "}
data: {"type":"token","content":"**"}
data: {"type":"token","content":"팀"}
data: {"type":"token","content":" 빌"}
data: {"type":"token","content":"딩"}
data: {"type":"token","content":" 워"}
data: {"type":"token","content":"크"}
data: {"type":"token","content":"샵"}
data: {"type":"token","content":"**\n"}
data: {"type":"token","content":"   "}
data: {"type":"token","content":"- "}
data: {"type":"token","content":"시"}
data: {"type":"token","content":"간"}
data: {"type":"token","content":": "}
data: {"type":"token","content":"11"}
data: {"type":"token","content":"월"}
data: {"type":"token","content":" 10"}
data: {"type":"token","content":"일"}
data: {"type":"token","content":" 10"}
data: {"type":"token","content":":00"}
data: {"type":"token","content":" ~ "}
data: {"type":"token","content":"12"}
data: {"type":"token","content":":00\n"}
data: {"type":"token","content":"   "}
data: {"type":"token","content":"- "}
data: {"type":"token","content":"장"}
data: {"type":"token","content":"소"}
data: {"type":"token","content":": "}
data: {"type":"token","content":"컨"}
data: {"type":"token","content":"퍼"}
data: {"type":"token","content":"런"}
data: {"type":"token","content":"스"}
data: {"type":"token","content":"홀"}
data: {"type":"token","content":" A"}

data: {"type":"done","content":{"requestId":"req_123","timestamp":"2024-11-02T10:30:15Z","metadata":{"tokens":85,"durationMs":15000,"llmProvider":"HybridRAG"}}}

data: [DONE]
```

**최종 응답 (렌더링):**
```
홍길동님의 일정은 다음과 같습니다:

1. **조식**
   - 시간: 11월 10일 07:30 ~ 09:00
   - 장소: 호텔 레스토랑

2. **팀 빌딩 워크샵**
   - 시간: 11월 10일 10:00 ~ 12:00
   - 장소: 컨퍼런스홀 A
```

---

#### 4-2. 개인 정보 질문

```http
POST http://localhost:5101/v1/chat/stream
X-API-Key: tenant_ooo_company_key_12345
Content-Type: application/json

{
  "question": "내 정보 알려줘",
  "metadata": {
    "domain": "convention",
    "context_id": 42,
    "user": {
      "id": "guest_101",
      "role": "guest"
    }
  }
}
```

**응답:**
```
홍길동님의 정보입니다:

- 이름: 홍길동
- 소속: OOO 주식회사 개발팀
- 직책: 팀장
- 연락처: 010-1234-5678
- 이메일: hong@ooo.com
- 그룹: A그룹
- 숙소: 1203호
- 식사: 채식
- 특이사항: 휠체어 필요
```

---

#### 4-3. 일반 행사 정보 질문

```http
POST http://localhost:5101/v1/chat/stream
X-API-Key: tenant_ooo_company_key_12345
Content-Type: application/json

{
  "question": "체크인은 언제 해?",
  "metadata": {
    "domain": "convention",
    "context_id": 42,
    "user": {
      "id": "guest_101",
      "role": "guest"
    }
  }
}
```

**처리:**
- Intent: DocumentSearch (문서 검색)
- Vector 검색: "체크인" 키워드로 공지사항 검색
- 결과: notice_301 (체크인 안내)

**응답:**
```
호텔 체크인은 15:00부터 가능합니다. 프론트에서 명찰을 수령하세요.
```

---

## 접근 권한 로직

### 1. Public 데이터 (모든 Guest 접근 가능)
- Convention 정보
- Schedule (전체 일정)
- Notice (공지사항)
- 업로드된 문서 (accessLevel="public")

### 2. Private 데이터 (본인만 접근 가능)
- Guest 개인 정보
- Guest Attributes (숙소, 식사 등)
- Personal Schedule (배정된 일정)

### 3. Department/Group 데이터 (같은 그룹만 접근)
- allowedDepartments: ["개발팀", "영업팀"]
- allowedGroups: ["A그룹"]

### 검색 시 자동 필터링

```csharp
// HybridRagService.cs
var filter = new Dictionary<string, object>
{
    ["tenantId"] = tenantId,
    ["$or"] = new[]
    {
        new { accessLevel = "public" },
        new { allowedUsers = new { contains = userId } },
        new { allowedDepartments = new { contains = userDepartment } }
    }
};
```

---

## Convention 앱과의 통합 방법

### Option 1: Webhook (실시간 동기화)

Convention 앱에서 데이터 생성/수정 시 ChatbotPlatform으로 자동 전송:

```csharp
// Convention 앱: Services/Guest/GuestService.cs
public async Task<Guest> CreateGuestAsync(Guest guest)
{
    var created = await _unitOfWork.Guests.AddAsync(guest);
    await _unitOfWork.SaveChangesAsync();

    // ChatbotPlatform으로 전송
    await _chatbotPlatformClient.IngestGuestAsync(new GuestData
    {
        GuestId = created.Id,
        Name = created.Name,
        Phone = created.Phone,
        // ...
    });

    return created;
}
```

### Option 2: 배치 동기화 (주기적)

매일 또는 매시간 전체 Convention 데이터를 동기화:

```csharp
// Convention 앱: Services/Chatbot/ChatbotSyncService.cs
public async Task SyncConventionDataAsync(int conventionId)
{
    var convention = await _unitOfWork.Conventions.GetByIdAsync(conventionId);
    var guests = await _unitOfWork.Guests.GetByConventionIdAsync(conventionId);
    var schedules = await _unitOfWork.Schedules.GetByConventionIdAsync(conventionId);

    var payload = new ConventionDataPayload
    {
        ConventionId = convention.Id,
        Title = convention.Title,
        // ...
        Guests = guests.Select(g => MapToGuestData(g)).ToList(),
        Schedules = schedules.Select(s => MapToScheduleData(s)).ToList()
    };

    await _chatbotPlatformClient.IngestConventionDataAsync(payload);
}
```

### Option 3: API Proxy (실시간 쿼리)

ChatbotPlatform이 Convention 앱 API를 직접 호출:

```csharp
// ChatbotPlatform: Services/ConventionApiClient.cs
public async Task<GuestData> GetGuestDataAsync(int guestId)
{
    var response = await _httpClient.GetAsync($"/api/guests/{guestId}");
    var guest = await response.Content.ReadFromJsonAsync<Guest>();

    return MapToGuestData(guest);
}
```

---

## 테스트 시나리오

### 1. Tenant 등록 확인
```sql
SELECT * FROM Tenants WHERE Domain = 'ooo_company';
```

### 2. 인제스트 결과 확인
```sql
-- Entities
SELECT * FROM GraphEntities WHERE TenantId = 1;

-- Relationships
SELECT * FROM GraphRelationships WHERE TenantId = 1;

-- Vectors (InMemory이므로 재시작 시 초기화됨)
```

### 3. Chat API 테스트
Postman 또는 cURL로 SSE 스트리밍 테스트

---

## 다음 단계

1. [x] 온톨로지 스키마 설계
2. [x] Document Parser 구현
3. [x] Convention Ontology Service 구현
4. [x] File Upload Controller 구현
5. [ ] MSSQL Vector Store 구현 (현재 InMemory)
6. [ ] PDF 파서 라이브러리 추가 (iText7)
7. [ ] Convention 앱 Webhook 통합
8. [ ] Admin API (Tenant 관리)
9. [ ] 프론트엔드 (Vue 3) SDK

---

## 참고 문서

- `ONTOLOGY_SCHEMA.md` - 온톨로지 구조 상세
- `CHATBOT_PLATFORM_ARCHITECTURE.md` - 전체 아키텍처
- `CLAUDE.md` - 기존 Convention 앱 구조
