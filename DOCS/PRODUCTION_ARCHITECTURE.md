# Production 멀티테넌트 아키텍처 (실용적 설계)

## 🎯 클라이언트 요구사항 기반 설계

### 클라이언트가 제공할 수 있는 정보
```
1. 회사Key (TenantId/ApiKey)
2. 유저Key (UserId)
3. 유저Description (부서정보, 직위, 하위부서 정보)
```

### 클라이언트 액션 (데이터 업로드)
```
1. 공통데이터 업로드
   - 모든 사용자가 접근 가능한 데이터
   - 예: 회사 소개, 복리후생 안내, 공지사항

2. 개인화데이터 업로드
   - 유저Key + 메타데이터
   - 특정 사용자만 접근 가능
   - 예: 개인 일정, 숙소 배정, 급여 정보

3. 부서단위 데이터 업로드
   - 부서정보 + 메타데이터
   - 특정 부서 사용자만 접근 가능
   - 예: 부서 프로젝트, 부서 예산, 팀 일정
```

---

## 🏗️ 시스템 아키텍처

```
┌──────────────────────────────────────────────────────────┐
│              ChatbotPlatform (SaaS Platform)             │
│                                                          │
│  ┌────────────────────────────────────────────────┐     │
│  │         Tenant Registry                        │     │
│  │  - TenantId                                    │     │
│  │  - Company Name                                │     │
│  │  - API Key                                     │     │
│  └────────────────────────────────────────────────┘     │
│                                                          │
│  ┌────────────────────────────────────────────────┐     │
│  │         Vector Store (접근 레벨 기반)          │     │
│  │                                                │     │
│  │  [embedding] + metadata {                      │     │
│  │    tenantId: 1,                                │     │
│  │    accessLevel: "public" | "private" | "dept", │     │
│  │    userKey: "user_101",        // if private   │     │
│  │    deptInfo: "개발팀",          // if dept     │     │
│  │    content: "실제 데이터"                       │     │
│  │  }                                             │     │
│  └────────────────────────────────────────────────┘     │
│                                                          │
│  ┌────────────────────────────────────────────────┐     │
│  │         User Context Store (선택)              │     │
│  │  - UserKey → UserDescription 매핑             │     │
│  │  - 부서, 직위, 하위부서 정보 캐싱              │     │
│  └────────────────────────────────────────────────┘     │
└──────────────────────────────────────────────────────────┘
         ▲                 ▲                 ▲
         │ Upload          │ Upload          │ Upload
         │ (Public)        │ (Private)       │ (Dept)
         │                 │                 │
   ┌─────┴──────┐   ┌──────┴──────┐   ┌─────┴──────┐
   │ Client A   │   │ Client B    │   │ Client C   │
   │ OOO 주식   │   │ ABC 병원    │   │ XYZ 쇼핑   │
   └────────────┘   └─────────────┘   └────────────┘
```

---

## 📡 API 설계

### 1. Tenant 등록 (관리자용)

```http
POST /api/admin/tenants
Content-Type: application/json

{
  "companyName": "OOO 주식회사",
  "domain": "ooo_convention",
  "contactEmail": "admin@ooo.com"
}

Response:
{
  "tenantId": 1,
  "apiKey": "tenant_ooo_abc123xyz",
  "createdAt": "2024-11-03T10:00:00Z"
}
```

---

### 2. 공통데이터 업로드

**용도:** 전체 직원이 접근 가능한 공통 정보

```http
POST /api/data/upload/common
X-API-Key: tenant_ooo_abc123xyz
Content-Type: application/json

{
  "dataType": "company_policy",
  "title": "2024년 복리후생 제도 안내",
  "content": "전 직원 대상 복리후생 제도 안내...",
  "category": "hr",
  "metadata": {
    "effectiveDate": "2024-01-01",
    "department": "인사팀"
  }
}

Response:
{
  "success": true,
  "documentId": "doc_common_001",
  "vectorsCreated": 5,
  "accessLevel": "public"
}
```

**Vector Store 저장:**
```json
{
  "embedding": [0.123, 0.456, ...],
  "metadata": {
    "tenantId": 1,
    "accessLevel": "public",
    "documentId": "doc_common_001",
    "dataType": "company_policy",
    "category": "hr"
  },
  "content": "2024년 복리후생 제도 안내\n전 직원 대상..."
}
```

**쿼리 예시:**
```
User (누구든지): "회사 복리후생 제도는 뭐가 있어?"
→ Vector Search (tenantId=1, accessLevel="public")
→ 응답: "2024년 복리후생 제도에는..."
```

---

### 3. 개인화데이터 업로드

**용도:** 특정 사용자만 접근 가능한 개인 정보

```http
POST /api/data/upload/personal
X-API-Key: tenant_ooo_abc123xyz
Content-Type: application/json

{
  "userKey": "user_hong_101",
  "userDescription": {
    "name": "홍길동",
    "department": "개발팀",
    "position": "팀장",
    "email": "hong@ooo.com"
  },
  "dataType": "personal_info",
  "data": {
    "room": "1203호",
    "meal": "채식",
    "tshirt": "XL",
    "schedule": [
      { "time": "07:30", "event": "조식", "location": "호텔 1층" },
      { "time": "10:00", "event": "팀 빌딩 워크샵", "location": "컨퍼런스홀 A" }
    ]
  }
}

Response:
{
  "success": true,
  "documentId": "doc_personal_hong_101",
  "vectorsCreated": 3,
  "accessLevel": "private",
  "userKey": "user_hong_101"
}
```

**Vector Store 저장:**
```json
{
  "embedding": [0.789, 0.012, ...],
  "metadata": {
    "tenantId": 1,
    "accessLevel": "private",
    "userKey": "user_hong_101",
    "documentId": "doc_personal_hong_101",
    "dataType": "personal_info"
  },
  "content": "홍길동 개인 정보\n숙소: 1203호\n식사: 채식\n일정: 조식(07:30 호텔 1층)..."
}
```

**쿼리 예시:**
```
User (userKey="user_hong_101"): "내 숙소는 어디야?"
→ Vector Search (tenantId=1, accessLevel="private", userKey="user_hong_101")
→ 응답: "홍길동님의 숙소는 1203호입니다."

User (userKey="user_kim_102"): "내 숙소는 어디야?"
→ Vector Search (tenantId=1, accessLevel="private", userKey="user_kim_102")
→ 홍길동 데이터는 검색 안됨 (userKey 불일치) ✅ 격리
```

---

### 4. 부서단위 데이터 업로드

**용도:** 특정 부서 소속 직원만 접근 가능

```http
POST /api/data/upload/department
X-API-Key: tenant_ooo_abc123xyz
Content-Type: application/json

{
  "deptInfo": {
    "department": "개발팀",
    "subDepartments": ["프론트엔드팀", "백엔드팀", "DevOps팀"]
  },
  "dataType": "dept_project",
  "title": "Q4 프로젝트 일정",
  "content": "개발팀 Q4 주요 프로젝트...",
  "data": {
    "projects": [
      { "name": "신규 기능 개발", "deadline": "2024-12-15", "team": "백엔드팀" },
      { "name": "UI 리뉴얼", "deadline": "2024-11-30", "team": "프론트엔드팀" }
    ]
  }
}

Response:
{
  "success": true,
  "documentId": "doc_dept_dev_001",
  "vectorsCreated": 4,
  "accessLevel": "department",
  "department": "개발팀"
}
```

**Vector Store 저장:**
```json
{
  "embedding": [0.345, 0.678, ...],
  "metadata": {
    "tenantId": 1,
    "accessLevel": "department",
    "department": "개발팀",
    "subDepartments": ["프론트엔드팀", "백엔드팀", "DevOps팀"],
    "documentId": "doc_dept_dev_001",
    "dataType": "dept_project"
  },
  "content": "개발팀 Q4 프로젝트 일정\n신규 기능 개발 (백엔드팀, 12/15)..."
}
```

**쿼리 예시:**
```
User (userDescription.department="개발팀"): "우리 팀 프로젝트 일정은?"
→ Vector Search (tenantId=1, accessLevel="department", department="개발팀")
→ 응답: "개발팀 Q4 프로젝트는..."

User (userDescription.department="영업팀"): "우리 팀 프로젝트 일정은?"
→ Vector Search (tenantId=1, accessLevel="department", department="영업팀")
→ 개발팀 데이터는 검색 안됨 (부서 불일치) ✅ 격리
```

---

### 5. 배치 업로드 (편의 기능)

```http
POST /api/data/upload/batch
X-API-Key: tenant_ooo_abc123xyz
Content-Type: application/json

{
  "uploads": [
    {
      "type": "common",
      "data": { "title": "회사 소개", "content": "..." }
    },
    {
      "type": "personal",
      "userKey": "user_hong_101",
      "data": { "room": "1203호" }
    },
    {
      "type": "personal",
      "userKey": "user_kim_102",
      "data": { "room": "1204호" }
    },
    {
      "type": "department",
      "deptInfo": { "department": "개발팀" },
      "data": { "project": "..." }
    }
  ]
}

Response:
{
  "success": true,
  "results": [
    { "index": 0, "success": true, "documentId": "doc_001" },
    { "index": 1, "success": true, "documentId": "doc_002" },
    { "index": 2, "success": true, "documentId": "doc_003" },
    { "index": 3, "success": true, "documentId": "doc_004" }
  ],
  "totalVectors": 15
}
```

---

## 🔍 쿼리 처리 (접근 제어)

### Chat API 요청 형식

```http
POST /v1/chat/stream
X-API-Key: tenant_ooo_abc123xyz
Content-Type: application/json

{
  "question": "내 일정 알려줘",
  "userKey": "user_hong_101",
  "userDescription": {
    "name": "홍길동",
    "department": "개발팀",
    "position": "팀장",
    "subDepartments": ["프론트엔드팀"]  // 하위 부서 관리자인 경우
  }
}
```

### 접근 제어 로직 (Vector Search 필터)

```csharp
public async Task<List<VectorSearchResult>> SearchWithAccessControl(
    int tenantId,
    string query,
    string userKey,
    UserDescription userDescription)
{
    var filters = new List<MetadataFilter>();

    // 1. Tenant 격리 (필수)
    filters.Add(new MetadataFilter("tenantId", tenantId));

    // 2. 접근 레벨별 필터 (OR 조건)
    var accessFilters = new OrFilter(
        // 2-1. Public 데이터: 모든 사용자 접근 가능
        new MetadataFilter("accessLevel", "public"),

        // 2-2. Private 데이터: userKey 일치 시만
        new AndFilter(
            new MetadataFilter("accessLevel", "private"),
            new MetadataFilter("userKey", userKey)
        ),

        // 2-3. Department 데이터: 부서 일치 시만
        new AndFilter(
            new MetadataFilter("accessLevel", "department"),
            new OrFilter(
                new MetadataFilter("department", userDescription.Department),
                new ArrayContainsFilter("subDepartments", userDescription.SubDepartments)
            )
        )
    );

    filters.Add(accessFilters);

    // Vector Search 실행
    return await _vectorStore.SearchAsync(query, filters, topK: 5);
}
```

---

## 📊 데이터 모델

### Tenant Entity (변경 없음)
```csharp
public class Tenant
{
    public int Id { get; set; }
    public string Name { get; set; }
    public string ApiKey { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
}
```

### Vector Store Metadata (확장)
```csharp
public class VectorMetadata
{
    public int TenantId { get; set; }
    public string DocumentId { get; set; }
    public string DataType { get; set; }  // "company_policy", "personal_info", "dept_project"

    // 접근 제어
    public string AccessLevel { get; set; }  // "public", "private", "department"

    // Private 데이터용
    public string? UserKey { get; set; }

    // Department 데이터용
    public string? Department { get; set; }
    public List<string>? SubDepartments { get; set; }

    // 추가 메타데이터
    public Dictionary<string, object>? CustomMetadata { get; set; }
}
```

### User Context (Request 시 전달)
```csharp
public class UserContext
{
    public string UserKey { get; set; }
    public string Name { get; set; }
    public string Department { get; set; }
    public string Position { get; set; }
    public List<string>? SubDepartments { get; set; }  // 하위 부서 (관리자인 경우)
    public string? Email { get; set; }
}
```

---

## 🎯 시나리오 예시

### 시나리오 1: 공통 질문 (모든 사용자)

**Upload (공통 데이터):**
```json
POST /api/data/upload/common
{
  "title": "회사 주차장 안내",
  "content": "지하 1-3층에 주차 가능합니다. 시간당 2,000원이며 직원은 1시간 무료입니다.",
  "category": "facility"
}
```

**Query:**
```json
POST /v1/chat/stream
{
  "question": "주차장은 어디에 있어?",
  "userKey": "user_anyone"  // 누구든지
}
```

**Response:**
```
회사 주차장은 지하 1-3층에 있으며, 시간당 2,000원입니다.
직원분은 1시간 무료 주차가 가능합니다.
```

---

### 시나리오 2: 개인 질문

**Upload (개인 데이터):**
```json
POST /api/data/upload/personal
{
  "userKey": "user_hong_101",
  "data": {
    "room": "1203호",
    "meal": "채식",
    "schedule": [...]
  }
}
```

**Query (홍길동):**
```json
POST /v1/chat/stream
{
  "question": "내 숙소는 어디야?",
  "userKey": "user_hong_101"
}
```

**Response:**
```
홍길동님의 숙소는 1203호입니다.
```

**Query (김철수 - 다른 사용자):**
```json
POST /v1/chat/stream
{
  "question": "홍길동 숙소는 어디야?",
  "userKey": "user_kim_102"
}
```

**Response:**
```
죄송합니다. 개인 정보는 본인만 조회할 수 있습니다.
(Vector Search에서 홍길동 데이터가 필터링됨)
```

---

### 시나리오 3: 부서 질문

**Upload (부서 데이터):**
```json
POST /api/data/upload/department
{
  "deptInfo": { "department": "개발팀" },
  "title": "개발팀 코드 리뷰 가이드라인",
  "content": "코드 리뷰는 최소 2명 이상 승인..."
}
```

**Query (개발팀 직원):**
```json
POST /v1/chat/stream
{
  "question": "코드 리뷰 절차는?",
  "userKey": "user_hong_101",
  "userDescription": { "department": "개발팀" }
}
```

**Response:**
```
개발팀 코드 리뷰는 최소 2명 이상의 승인이 필요합니다...
```

**Query (영업팀 직원):**
```json
POST /v1/chat/stream
{
  "question": "코드 리뷰 절차는?",
  "userKey": "user_park_201",
  "userDescription": { "department": "영업팀" }
}
```

**Response:**
```
죄송합니다. 관련 정보를 찾을 수 없습니다.
(개발팀 데이터가 필터링됨)
```

---

### 시나리오 4: 하위 부서 관리자

**Upload (하위 부서 데이터):**
```json
POST /api/data/upload/department
{
  "deptInfo": {
    "department": "개발팀",
    "subDepartments": ["백엔드팀"]
  },
  "title": "백엔드팀 Sprint 계획",
  "content": "..."
}
```

**Query (개발팀장 - 전체 개발팀 관리):**
```json
POST /v1/chat/stream
{
  "question": "백엔드팀 Sprint 계획은?",
  "userKey": "user_hong_101",
  "userDescription": {
    "department": "개발팀",
    "position": "팀장",
    "subDepartments": ["백엔드팀", "프론트엔드팀", "DevOps팀"]
  }
}
```

**Response:**
```
백엔드팀 Sprint 계획은...
(subDepartments에 "백엔드팀" 포함 → 접근 가능)
```

---

## 🔄 데이터 업데이트/삭제

### Update (재업로드)
```http
POST /api/data/upload/personal
{
  "userKey": "user_hong_101",
  "data": { "room": "1205호" }  // 변경됨
}

→ 기존 "1203호" 데이터 삭제 + 새 "1205호" 데이터 삽입
```

### Delete
```http
DELETE /api/data/{documentId}
X-API-Key: tenant_ooo_abc123xyz

→ Vector Store에서 해당 documentId 삭제
```

### Bulk Delete (유저 퇴사 시)
```http
DELETE /api/data/user/{userKey}
X-API-Key: tenant_ooo_abc123xyz

→ 해당 userKey의 모든 개인 데이터 삭제
```

---

## 📈 확장성 분석

### 데이터 크기 추정 (100개 회사)

| 데이터 타입 | 개당 크기 | 회사당 개수 | 100개 회사 총합 |
|------------|----------|-----------|----------------|
| 공통 데이터 | 5KB      | 100개     | 50MB          |
| 개인 데이터 | 2KB      | 1,000명   | 200MB         |
| 부서 데이터 | 3KB      | 50개      | 15MB          |
| **Total**  |          |           | **26.5GB**    |

**Vector Store (Embedding만):**
- 384차원 × 4바이트 = 1.5KB/벡터
- 100개 회사 × 5,000개 벡터 = 750MB (메타데이터 포함)

**비교:**
- 기존 설계 (전체 복제): 350GB
- 개선 설계 (Federation): 150MB (메타데이터만)
- **현재 설계 (클라이언트 업로드): 27GB** ✅

**결론:**
- 100개 회사: 27GB (관리 가능)
- 1,000개 회사: 270GB (샤딩 필요)
- **충분히 확장 가능**

---

## ✅ 장점

### 1. 클라이언트 친화적
- ❌ 클라이언트 DB 구조 공개 불필요
- ❌ API 엔드포인트 구축 불필요
- ✅ 단순 업로드 API 호출만

### 2. 데이터 주권
- ✅ 클라이언트가 올릴 데이터만 선택
- ✅ 민감 정보는 업로드 안 해도 됨
- ✅ 삭제 요청 시 즉시 삭제

### 3. 명확한 접근 제어
- ✅ 3단계: public / private / department
- ✅ userKey, deptInfo 기반 필터링
- ✅ 완벽한 격리 보장

### 4. 확장 가능
- ✅ 100개 회사: 27GB
- ✅ 1,000개 회사: 270GB (샤딩 가능)
- ✅ 동기화 문제 없음 (클라이언트 주도 업로드)

### 5. 유연한 통합
- ✅ Webhook: 데이터 변경 시 자동 업로드
- ✅ Batch: 주기적 전체 동기화
- ✅ Manual: 관리자 수동 업로드

---

## 🚀 구현 우선순위

### Phase 1: 기본 인프라 (1주)
- [x] Tenant 등록 API
- [ ] 공통데이터 업로드 API
- [ ] Vector Store 메타데이터 확장
- [ ] 접근 제어 로직 구현

### Phase 2: 개인화 기능 (1주)
- [ ] 개인화데이터 업로드 API
- [ ] userKey 기반 필터링
- [ ] User Context 처리

### Phase 3: 부서 기능 (1주)
- [ ] 부서단위 업로드 API
- [ ] deptInfo 기반 필터링
- [ ] 하위 부서 계층 처리

### Phase 4: 편의 기능 (1주)
- [ ] 배치 업로드 API
- [ ] 데이터 업데이트/삭제
- [ ] Webhook 통합

### Phase 5: 모니터링 (1주)
- [ ] 업로드 통계 대시보드
- [ ] 쿼리 성능 모니터링
- [ ] 접근 로그 추적

**Total: 5주로 Production-ready**

---

## 🎯 Convention App 통합 예시

### 기존 Convention App 코드 (최소 변경)

```csharp
// 1. Convention 생성 시 - 공통 데이터 업로드
public async Task<Convention> CreateConventionAsync(Convention convention)
{
    // 기존 로직
    await _context.Conventions.AddAsync(convention);
    await _context.SaveChangesAsync();

    // ✅ ChatbotPlatform에 공통 데이터 업로드
    await _chatbotClient.UploadCommonDataAsync(new
    {
        title = convention.Title,
        content = $"행사명: {convention.Title}\n기간: {convention.StartDate} - {convention.EndDate}",
        category = "convention_info"
    });

    return convention;
}

// 2. Guest 추가 시 - 개인 데이터 업로드
public async Task<Guest> AddGuestAsync(Guest guest)
{
    // 기존 로직
    await _context.Guests.AddAsync(guest);
    await _context.SaveChangesAsync();

    // ✅ ChatbotPlatform에 개인 데이터 업로드
    await _chatbotClient.UploadPersonalDataAsync(new
    {
        userKey = $"guest_{guest.GuestId}",
        userDescription = new
        {
            name = guest.Name,
            department = guest.Department,
            position = guest.Position
        },
        data = new
        {
            room = guest.Attributes.FirstOrDefault(a => a.Key == "room")?.Value,
            meal = guest.Attributes.FirstOrDefault(a => a.Key == "meal")?.Value
        }
    });

    return guest;
}

// 3. 부서별 공지 - 부서 데이터 업로드
public async Task CreateDepartmentNoticeAsync(Notice notice, string department)
{
    // 기존 로직
    await _context.Notices.AddAsync(notice);
    await _context.SaveChangesAsync();

    // ✅ ChatbotPlatform에 부서 데이터 업로드
    await _chatbotClient.UploadDepartmentDataAsync(new
    {
        deptInfo = new { department = department },
        title = notice.Title,
        content = notice.Content
    });
}
```

---

## 🎉 결론

### 이 설계가 최적인 이유

1. **실용적** - 클라이언트가 실제로 제공할 수 있는 정보 기반
2. **단순** - Federation보다 구현 간단
3. **확장 가능** - 100-1000개 회사 대응 가능
4. **안전** - 명확한 접근 제어 (public/private/dept)
5. **유연** - 클라이언트가 올릴 데이터 선택 가능

### 기존 설계 비교

| 항목 | 데이터 복제 | Federation | **클라이언트 업로드** |
|------|------------|------------|---------------------|
| 확장성 | ❌ 낮음 | ✅ 높음 | ✅ 높음 |
| 구현 복잡도 | ✅ 낮음 | ❌ 높음 | ✅ 중간 |
| 클라이언트 부담 | ❌ 높음 | ❌ 매우 높음 | ✅ 낮음 |
| 데이터 주권 | ❌ 없음 | ✅ 있음 | ✅ 있음 |
| 동기화 | ❌ 필요 | ✅ 불필요 | ✅ 불필요 |
| **총점** | 2/5 | 3/5 | **5/5** ⭐ |

### 권장사항
**이 설계로 즉시 구현 시작 가능합니다!**
