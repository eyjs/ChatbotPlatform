# ChatbotPlatform 최종 아키텍처 (확장 가능한 설계)

## 🚨 기존 설계의 문제점

### Over-Engineering
```
❌ GraphEntity (복잡)
❌ GraphRelationship (복잡)
❌ Knowledge Graph BFS 탐색 (불필요)
❌ 온톨로지 구조 (오버스펙)

→ 복잡도만 증가, 확장성 저하
```

### 확장 불가능
```
- GraphEntity에 데이터 저장 → 50개 회사 시 폭발
- Vector Store + Knowledge Graph 이중 관리 → 동기화 문제
- 파일 업로드 처리 미흡
```

---

## ✅ 새로운 설계 원칙

### 1. Vector Store가 모든 것의 중심
```
모든 데이터 = Vector Store에 임베딩 + 메타데이터
Knowledge Graph 제거 → 단순화
```

### 2. 파일 업로드를 1급 시민으로
```
PDF, JSON, Markdown → 파싱 → 청킹 → 임베딩 → Vector Store
```

### 3. 메타데이터로 모든 것 해결
```
접근 제어 → metadata.accessLevel
사용자 필터링 → metadata.userKey
부서 필터링 → metadata.department
검색 → metadata 필터 + 유사도
```

### 4. 간단한 데이터 모델
```
Tenants (회사)
Documents (원본 파일 메타데이터)
VectorChunks (임베딩 + 메타데이터)

끝! 3개 테이블만
```

---

## 🏗️ 시스템 아키텍처

```
┌────────────────────────────────────────────────────────┐
│              ChatbotPlatform (SaaS)                    │
│                                                        │
│  ┌──────────────────────────────────────────────┐     │
│  │  Tenants (회사 정보)                          │     │
│  │  - Id, Name, ApiKey                          │     │
│  └──────────────────────────────────────────────┘     │
│                                                        │
│  ┌──────────────────────────────────────────────┐     │
│  │  Documents (원본 파일 메타데이터)             │     │
│  │  - Id, TenantId, FileName, FileType          │     │
│  │  - AccessLevel, UserKey, Department          │     │
│  │  - UploadedAt, FileSize, Status              │     │
│  └──────────────────────────────────────────────┘     │
│                                                        │
│  ┌──────────────────────────────────────────────┐     │
│  │  VectorChunks (임베딩 데이터)                 │     │
│  │  - Id, DocumentId, ChunkIndex                │     │
│  │  - Content (청크 텍스트)                      │     │
│  │  - Embedding (벡터)                          │     │
│  │  - Metadata (JSON: 접근 제어 + 커스텀)        │     │
│  └──────────────────────────────────────────────┘     │
│                                                        │
│  ┌──────────────────────────────────────────────┐     │
│  │  Vector Store (MSSQL or In-Memory)           │     │
│  │  - Search by similarity + metadata filter    │     │
│  └──────────────────────────────────────────────┘     │
└────────────────────────────────────────────────────────┘
```

---

## 📊 데이터 모델

### 1. Tenant (회사)
```sql
CREATE TABLE Tenants (
    Id INT PRIMARY KEY IDENTITY,
    Name NVARCHAR(200) NOT NULL,
    Domain NVARCHAR(50) NOT NULL UNIQUE,
    ApiKey NVARCHAR(100) NOT NULL UNIQUE,
    CreatedAt DATETIME2 DEFAULT GETUTCDATE(),
    IsActive BIT DEFAULT 1,

    -- Settings
    MaxStorageGB INT DEFAULT 10,
    MaxUsersPerMonth INT DEFAULT 10000,

    INDEX IX_ApiKey (ApiKey),
    INDEX IX_Domain (Domain)
);
```

### 2. Document (원본 파일 메타데이터)
```sql
CREATE TABLE Documents (
    Id INT PRIMARY KEY IDENTITY,
    TenantId INT NOT NULL,

    -- 파일 정보
    FileName NVARCHAR(500) NOT NULL,
    FileType NVARCHAR(20) NOT NULL,  -- "PDF", "JSON", "MARKDOWN"
    FileSizeBytes BIGINT NOT NULL,
    FileHash NVARCHAR(64),  -- SHA256 해시 (중복 방지)

    -- 접근 제어
    AccessLevel NVARCHAR(20) NOT NULL,  -- "public", "private", "department"
    UserKey NVARCHAR(100),  -- AccessLevel="private"인 경우
    Department NVARCHAR(100),  -- AccessLevel="department"인 경우

    -- 처리 상태
    Status NVARCHAR(20) DEFAULT 'pending',  -- "pending", "processing", "completed", "failed"
    ChunkCount INT DEFAULT 0,
    ProcessedAt DATETIME2,
    ErrorMessage NVARCHAR(MAX),

    -- 메타데이터
    Category NVARCHAR(50),
    Tags NVARCHAR(500),  -- CSV
    CustomMetadata NVARCHAR(MAX),  -- JSON

    UploadedAt DATETIME2 DEFAULT GETUTCDATE(),
    UpdatedAt DATETIME2 DEFAULT GETUTCDATE(),

    FOREIGN KEY (TenantId) REFERENCES Tenants(Id) ON DELETE CASCADE,
    INDEX IX_TenantId (TenantId),
    INDEX IX_Status (Status),
    INDEX IX_FileHash (FileHash),
    INDEX IX_AccessLevel (AccessLevel, UserKey, Department)
);
```

### 3. VectorChunk (임베딩 청크)
```sql
CREATE TABLE VectorChunks (
    Id BIGINT PRIMARY KEY IDENTITY,
    DocumentId INT NOT NULL,
    TenantId INT NOT NULL,  -- 빠른 필터링을 위한 역정규화

    -- 청크 정보
    ChunkIndex INT NOT NULL,
    Content NVARCHAR(MAX) NOT NULL,
    ContentHash NVARCHAR(64),  -- 중복 방지

    -- 벡터 임베딩
    Embedding VARBINARY(MAX) NOT NULL,  -- 384차원 × 4바이트 = 1536바이트
    EmbeddingModel NVARCHAR(50) DEFAULT 'all-MiniLM-L6-v2',

    -- 메타데이터 (접근 제어 + 커스텀)
    Metadata NVARCHAR(MAX) NOT NULL,  -- JSON
    -- {
    --   "tenantId": 1,
    --   "accessLevel": "private",
    --   "userKey": "user_101",
    --   "department": "개발팀",
    --   "category": "personal_schedule",
    --   "sourceFile": "홍길동_일정.pdf",
    --   "pageNumber": 1,
    --   "custom": { ... }
    -- }

    CreatedAt DATETIME2 DEFAULT GETUTCDATE(),

    FOREIGN KEY (DocumentId) REFERENCES Documents(Id) ON DELETE CASCADE,
    FOREIGN KEY (TenantId) REFERENCES Tenants(Id) ON DELETE CASCADE,
    INDEX IX_TenantId (TenantId),
    INDEX IX_DocumentId (DocumentId, ChunkIndex),
    INDEX IX_ContentHash (ContentHash)
);
```

---

## 📤 데이터 제공 방법

### 방법 1: 파일 업로드 (Primary)

#### 1-1. PDF 업로드
```http
POST /api/upload/file
X-API-Key: tenant_ooo_abc123xyz
Content-Type: multipart/form-data

{
  "file": <PDF 파일>,
  "accessLevel": "private",
  "userKey": "user_hong_101",
  "category": "personal_schedule",
  "tags": "일정,워크샵,2024"
}

Response:
{
  "success": true,
  "documentId": 1,
  "fileName": "홍길동_일정.pdf",
  "fileSize": 245678,
  "status": "processing",
  "estimatedChunks": 8
}
```

**처리 흐름:**
```
1. PDF 업로드
2. Documents 테이블에 메타데이터 저장 (status="processing")
3. 백그라운드 작업 시작:
   a. PDF → 텍스트 추출 (iText7)
   b. 텍스트 → 청킹 (512 토큰, 50 토큰 오버랩)
   c. 각 청크 → 임베딩 생성
   d. VectorChunks 테이블에 저장
   e. Documents.Status = "completed", ChunkCount 업데이트
4. 클라이언트는 polling 또는 webhook으로 완료 확인
```

#### 1-2. JSON 업로드
```http
POST /api/upload/file
X-API-Key: tenant_ooo_abc123xyz
Content-Type: multipart/form-data

{
  "file": <JSON 파일>,
  "accessLevel": "department",
  "department": "개발팀",
  "category": "team_project"
}

JSON 파일 내용 예시:
{
  "project": "신규 기능 개발",
  "members": ["홍길동", "김철수"],
  "timeline": "2024-11-01 ~ 2024-12-31",
  "budget": 50000000,
  "milestones": [
    { "date": "2024-11-15", "task": "설계 완료" },
    { "date": "2024-12-01", "task": "개발 완료" }
  ]
}

Response:
{
  "success": true,
  "documentId": 2,
  "fileName": "개발팀_프로젝트.json",
  "status": "completed",  // JSON은 즉시 처리
  "chunkCount": 3
}
```

**처리 흐름:**
```
1. JSON 파싱
2. JSON을 읽기 쉬운 텍스트로 변환:
   "프로젝트명: 신규 기능 개발
    팀원: 홍길동, 김철수
    기간: 2024-11-01 ~ 2024-12-31
    예산: 50,000,000원
    마일스톤:
    - 2024-11-15: 설계 완료
    - 2024-12-01: 개발 완료"
3. 텍스트 청킹
4. 임베딩 생성 → VectorChunks 저장
```

#### 1-3. Markdown 업로드
```http
POST /api/upload/file
X-API-Key: tenant_ooo_abc123xyz
Content-Type: multipart/form-data

{
  "file": <Markdown 파일>,
  "accessLevel": "public",
  "category": "documentation"
}

Markdown 파일 내용 예시:
# 회사 복리후생 제도

## 건강검진
- 연 1회 종합건강검진 지원
- 배우자 포함

## 휴가 제도
- 연차: 15일
- 리프레시 휴가: 5년 근속 시 10일

Response:
{
  "success": true,
  "documentId": 3,
  "fileName": "복리후생.md",
  "status": "completed",
  "chunkCount": 5
}
```

**처리 흐름:**
```
1. Markdown → HTML → Plain Text (마크다운 구조 유지)
2. 섹션 단위로 청킹 (## 기준)
3. 임베딩 생성 → VectorChunks 저장
```

---

### 방법 2: API 업로드 (Secondary)

#### 2-1. 텍스트 직접 업로드
```http
POST /api/upload/text
X-API-Key: tenant_ooo_abc123xyz
Content-Type: application/json

{
  "title": "홍길동 숙소 배정 정보",
  "content": "홍길동님의 숙소는 1203호입니다. 체크인은 15시부터 가능합니다.",
  "accessLevel": "private",
  "userKey": "user_hong_101",
  "category": "room_assignment"
}

Response:
{
  "success": true,
  "documentId": 4,
  "chunkCount": 1
}
```

#### 2-2. 구조화 데이터 업로드 (JSON)
```http
POST /api/upload/structured
X-API-Key: tenant_ooo_abc123xyz
Content-Type: application/json

{
  "dataType": "personal_schedule",
  "userKey": "user_hong_101",
  "accessLevel": "private",
  "data": {
    "name": "홍길동",
    "schedules": [
      {
        "time": "07:30",
        "title": "조식",
        "location": "호텔 레스토랑 1층"
      },
      {
        "time": "10:00",
        "title": "팀 빌딩 워크샵",
        "location": "컨퍼런스홀 A"
      }
    ]
  }
}

Response:
{
  "success": true,
  "documentId": 5,
  "chunkCount": 2
}
```

---

## 🔍 쿼리 처리

### Chat API
```http
POST /v1/chat/stream
X-API-Key: tenant_ooo_abc123xyz
Content-Type: application/json

{
  "question": "내 숙소는 어디야?",
  "userKey": "user_hong_101",
  "userContext": {
    "name": "홍길동",
    "department": "개발팀",
    "position": "팀장"
  }
}
```

### 처리 흐름
```
1. API Key → tenantId 추출

2. Vector Search (메타데이터 필터링)
   SELECT TOP 5 *
   FROM VectorChunks
   WHERE TenantId = 1
     AND (
       JSON_VALUE(Metadata, '$.accessLevel') = 'public'
       OR (
         JSON_VALUE(Metadata, '$.accessLevel') = 'private'
         AND JSON_VALUE(Metadata, '$.userKey') = 'user_hong_101'
       )
       OR (
         JSON_VALUE(Metadata, '$.accessLevel') = 'department'
         AND JSON_VALUE(Metadata, '$.department') = '개발팀'
       )
     )
   ORDER BY VectorSimilarity(Embedding, @QueryEmbedding) DESC

3. 검색 결과:
   [
     {
       "content": "홍길동님의 숙소는 1203호입니다. 체크인은 15시부터...",
       "metadata": {
         "accessLevel": "private",
         "userKey": "user_hong_101",
         "category": "room_assignment",
         "sourceFile": "홍길동_일정.pdf"
       },
       "similarity": 0.92
     }
   ]

4. LLM에 컨텍스트 전달
   Prompt:
   "User: 홍길동 (개발팀 팀장)
    Question: 내 숙소는 어디야?

    Context:
    - 홍길동님의 숙소는 1203호입니다. 체크인은 15시부터...

    Answer:"

5. SSE 스트리밍 응답
   data: {"type":"token","content":"홍길동"}
   data: {"type":"token","content":"님의"}
   data: {"type":"token","content":" 숙소는"}
   data: {"type":"token","content":" **1203호**"}
   data: {"type":"token","content":"입니다"}
   ...
```

---

## 🛡️ 접근 제어 (3단계)

### Level 1: Public (공통)
```json
{
  "accessLevel": "public",
  "category": "company_info"
}

→ 모든 사용자 접근 가능
```

### Level 2: Private (개인)
```json
{
  "accessLevel": "private",
  "userKey": "user_hong_101",
  "category": "personal_schedule"
}

→ userKey="user_hong_101"인 사용자만 접근
```

### Level 3: Department (부서)
```json
{
  "accessLevel": "department",
  "department": "개발팀",
  "subDepartments": ["백엔드팀", "프론트엔드팀"],
  "category": "team_project"
}

→ department="개발팀" 또는 subDepartments에 포함된 사용자만 접근
```

---

## 📦 파일 처리 파이프라인

### PDF 처리
```csharp
public async Task<ProcessResult> ProcessPdfAsync(Document document, Stream pdfStream)
{
    // 1. PDF → 텍스트 추출
    var text = ExtractTextFromPdf(pdfStream);  // iText7 사용

    // 2. 텍스트 정제
    text = CleanText(text);  // 불필요한 공백, 특수문자 제거

    // 3. 청킹 (512 토큰, 50 토큰 오버랩)
    var chunks = ChunkText(text, maxTokens: 512, overlap: 50);

    // 4. 각 청크 임베딩 생성 + Vector Store 저장
    for (int i = 0; i < chunks.Count; i++)
    {
        var embedding = await _embeddingService.GenerateEmbeddingAsync(chunks[i].Text);

        var vectorChunk = new VectorChunk
        {
            DocumentId = document.Id,
            TenantId = document.TenantId,
            ChunkIndex = i,
            Content = chunks[i].Text,
            Embedding = EmbeddingToBytes(embedding),
            Metadata = JsonSerializer.Serialize(new
            {
                tenantId = document.TenantId,
                accessLevel = document.AccessLevel,
                userKey = document.UserKey,
                department = document.Department,
                category = document.Category,
                sourceFile = document.FileName,
                pageNumber = chunks[i].PageNumber,
                chunkIndex = i,
                totalChunks = chunks.Count
            })
        };

        await _context.VectorChunks.AddAsync(vectorChunk);
    }

    await _context.SaveChangesAsync();

    // 5. Document 상태 업데이트
    document.Status = "completed";
    document.ChunkCount = chunks.Count;
    document.ProcessedAt = DateTime.UtcNow;
    await _context.SaveChangesAsync();

    return new ProcessResult { ChunkCount = chunks.Count };
}
```

### JSON 처리
```csharp
public async Task<ProcessResult> ProcessJsonAsync(Document document, Stream jsonStream)
{
    // 1. JSON 파싱
    var json = await JsonSerializer.DeserializeAsync<JsonElement>(jsonStream);

    // 2. JSON → 읽기 쉬운 텍스트 변환
    var text = JsonToReadableText(json);
    // 예: { "name": "홍길동", "room": "1203호" }
    // → "이름: 홍길동\n숙소: 1203호"

    // 3. 청킹 (JSON은 보통 작아서 전체를 하나의 청크로)
    var chunks = ChunkText(text, maxTokens: 512, overlap: 50);

    // 4. 임베딩 + 저장 (PDF와 동일)
    // ...
}
```

### Markdown 처리
```csharp
public async Task<ProcessResult> ProcessMarkdownAsync(Document document, Stream mdStream)
{
    // 1. Markdown 읽기
    var markdown = await new StreamReader(mdStream).ReadToEndAsync();

    // 2. Markdown → Plain Text (구조 유지)
    var text = MarkdownToPlainText(markdown);
    // 헤더, 리스트 등 구조는 유지

    // 3. 섹션 단위로 청킹 (## 기준)
    var chunks = ChunkMarkdownBySections(text);

    // 4. 임베딩 + 저장
    // ...
}
```

---

## 🔄 데이터 업데이트/삭제

### 문서 업데이트 (재업로드)
```http
PUT /api/upload/file/{documentId}
X-API-Key: tenant_ooo_abc123xyz
Content-Type: multipart/form-data

{
  "file": <새로운 PDF 파일>
}

처리:
1. 기존 VectorChunks 삭제 (DocumentId 기준)
2. 새 파일 처리 (파싱 → 청킹 → 임베딩)
3. Document 메타데이터 업데이트
```

### 문서 삭제
```http
DELETE /api/upload/file/{documentId}
X-API-Key: tenant_ooo_abc123xyz

처리:
1. VectorChunks 삭제 (CASCADE)
2. Documents 삭제
```

### 사용자 데이터 일괄 삭제 (퇴사 시)
```http
DELETE /api/upload/user/{userKey}
X-API-Key: tenant_ooo_abc123xyz

처리:
1. Documents 테이블에서 UserKey로 필터링
2. 해당 Documents 삭제 (VectorChunks도 CASCADE 삭제)
```

---

## 📊 확장성 분석

### 데이터 크기 추정

| 항목 | 회사당 크기 | 100개 회사 | 1,000개 회사 |
|------|------------|-----------|-------------|
| Tenants | 1KB | 100KB | 1MB |
| Documents | 10MB | 1GB | 10GB |
| VectorChunks | 200MB | 20GB | 200GB |
| **Total** | **210MB** | **21GB** | **210GB** |

**VectorChunk 상세:**
- Content: 평균 500자 × 2바이트 = 1KB
- Embedding: 384차원 × 4바이트 = 1.5KB
- Metadata: JSON 500바이트
- **Total: 3KB/청크**
- 회사당 70,000개 청크 = 210MB

**결론:**
- 100개 회사: 21GB (단일 서버 가능)
- 1,000개 회사: 210GB (샤딩 또는 클러스터링)
- **충분히 확장 가능**

---

## 🚀 구현 우선순위

### Phase 1: 기본 인프라 (1주)
- [x] Tenant 등록 API
- [ ] Documents, VectorChunks 테이블 생성
- [ ] 파일 업로드 API 뼈대

### Phase 2: 파일 처리 (2주)
- [ ] PDF 파서 (iText7)
- [ ] JSON 파서
- [ ] Markdown 파서
- [ ] 텍스트 청킹 로직
- [ ] 백그라운드 작업 큐 (Hangfire)

### Phase 3: Vector Store (1주)
- [ ] MSSQL Vector Store 구현
- [ ] 임베딩 생성 서비스
- [ ] 유사도 검색 구현
- [ ] 메타데이터 필터링

### Phase 4: Chat API (1주)
- [ ] 쿼리 처리 로직
- [ ] 접근 제어 (3단계)
- [ ] LLM 통합
- [ ] SSE 스트리밍

### Phase 5: 관리 기능 (1주)
- [ ] 문서 업데이트/삭제
- [ ] 통계 대시보드
- [ ] 모니터링

**Total: 6주로 Production-ready**

---

## 🎯 Convention App 통합

### 기존 방식 (복잡)
```csharp
❌ ConventionOntologyService
❌ GraphEntity 생성
❌ GraphRelationship 생성
❌ Vector Store 동기화
```

### 새로운 방식 (단순)
```csharp
// 1. PDF 파일 업로드
var pdfFile = GenerateGuestSchedulePdf(guest);
await _chatbotClient.UploadFileAsync(
    file: pdfFile,
    accessLevel: "private",
    userKey: $"guest_{guest.GuestId}"
);

// 2. 또는 JSON 업로드
await _chatbotClient.UploadStructuredDataAsync(new
{
    userKey = $"guest_{guest.GuestId}",
    accessLevel = "private",
    data = new
    {
        name = guest.Name,
        room = guest.Room,
        schedules = guest.Schedules
    }
});

끝! 나머지는 ChatbotPlatform이 자동 처리
```

---

## ✅ 장점 요약

### 1. 단순함
- ✅ 3개 테이블만 (Tenants, Documents, VectorChunks)
- ❌ GraphEntity, GraphRelationship 제거
- ✅ Vector Store 중심의 명확한 아키텍처

### 2. 확장성
- ✅ 100개 회사: 21GB
- ✅ 1,000개 회사: 210GB
- ✅ 샤딩 가능

### 3. 유연성
- ✅ PDF, JSON, Markdown 모두 지원
- ✅ API 업로드도 지원
- ✅ 커스텀 메타데이터 자유롭게 추가

### 4. 보안
- ✅ 3단계 접근 제어 (public/private/department)
- ✅ 메타데이터 기반 자동 필터링
- ✅ 완벽한 테넌트 격리

### 5. 성능
- ✅ Vector Store 직접 쿼리
- ✅ 메타데이터 인덱스로 빠른 필터링
- ✅ 불필요한 조인 없음

---

## 🎉 결론

### 이것이 최종 설계인 이유
1. **단순함** - Knowledge Graph 제거, Vector Store만 사용
2. **확장성** - 1,000개 회사 대응 가능
3. **파일 업로드 우선** - PDF, JSON, MD 완벽 지원
4. **실용성** - 클라이언트 통합 간단
5. **유지보수성** - 3개 테이블, 명확한 책임

### 기존 설계와 비교

| 항목 | 기존 (Knowledge Graph) | 최종 (Vector Store 중심) |
|------|----------------------|-------------------------|
| 테이블 수 | 5개 | 3개 |
| 복잡도 | 높음 | 낮음 |
| 확장성 | 낮음 | 높음 |
| 파일 지원 | 미흡 | 완벽 |
| 유지보수 | 어려움 | 쉬움 |
| **추천도** | ❌ | ✅ |

**이 설계로 즉시 구현 시작!** 🚀
