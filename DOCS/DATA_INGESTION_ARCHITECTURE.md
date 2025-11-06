# Data Ingestion Architecture - RAG 데이터 수집 설계

## 문제 정의

각 클라이언트(테넌트)마다 데이터 형태가 완전히 다릅니다:
- **Convention**: 행사, 게스트, 스케줄, 공지사항
- **Hospital**: 환자, 예약, 의사, 처방전, 진료기록
- **Shopping**: 상품, 주문, 배송, 리뷰

이런 **이질적인 데이터**를 어떻게 받아서 RAG 시스템에 통합할 것인가?

---

## 해결 방안: 3-Track Data Ingestion

### Track 1: Structured Data (DB 데이터)
클라이언트가 **JSON 형태로 DB 레코드**를 보내면, 이를 벡터화하여 저장

### Track 2: Unstructured Documents (문서)
PDF, Word, Excel, Markdown 등 **파일 업로드**

### Track 3: API Integration (외부 연동)
클라이언트 API를 **주기적으로 Pull** 또는 **Webhook으로 Push**

---

## Architecture Overview

```
┌─────────────────────────────────────────────────────────────────┐
│                      Client Applications                        │
│  (Convention App, Hospital App, Shopping App)                   │
└────────────┬────────────────┬────────────────┬──────────────────┘
             │                │                │
   ┌─────────▼────────┐  ┌────▼─────────┐  ┌──▼──────────────┐
   │ Structured Data  │  │  Documents   │  │  API Webhooks   │
   │   (JSON API)     │  │ (File Upload)│  │  (Real-time)    │
   └─────────┬────────┘  └────┬─────────┘  └──┬──────────────┘
             │                │                │
   ┌─────────▼────────────────▼────────────────▼──────────────┐
   │          POST /v1/tenants/{id}/data/ingest               │
   │                  (Data Ingestion API)                    │
   └─────────┬──────────────────────────────────────────────┬─┘
             │                                              │
   ┌─────────▼────────────┐                    ┌───────────▼────────┐
   │  Schema Validator    │                    │  Document Parser   │
   │  - 테넌트 스키마 확인 │                    │  - PDF/DOCX/Excel  │
   │  - 필드 매핑         │                    │  - Text Extraction │
   └─────────┬────────────┘                    └───────────┬────────┘
             │                                              │
   ┌─────────▼──────────────────────────────────────────────▼────────┐
   │                   Document Chunking Service                     │
   │  - 텍스트를 적절한 크기로 분할                                    │
   │  - 컨텍스트 유지하며 청크 생성                                    │
   └─────────┬───────────────────────────────────────────────────────┘
             │
   ┌─────────▼───────────────────────────────────────────────────────┐
   │                   Embedding Service                             │
   │  - 각 청크를 벡터로 변환                                          │
   │  - 메타데이터 태깅 (tenantId, type, source, etc.)                │
   └─────────┬───────────────────────────────────────────────────────┘
             │
   ┌─────────▼───────────────────────────────────────────────────────┐
   │              Multi-tenant Vector Store                          │
   │  ┌──────────────┐  ┌──────────────┐  ┌──────────────┐         │
   │  │ Tenant A     │  │ Tenant B     │  │ Tenant C     │         │
   │  │ Vectors      │  │ Vectors      │  │ Vectors      │         │
   │  │ (isolated)   │  │ (isolated)   │  │ (isolated)   │         │
   │  └──────────────┘  └──────────────┘  └──────────────┘         │
   └─────────────────────────────────────────────────────────────────┘
```

---

## 1. Track 1: Structured Data Ingestion

### 1.1 API 정의

```http
POST /v1/tenants/{tenantId}/data/ingest/structured
Content-Type: application/json
X-API-Key: {tenant_api_key}

{
  "dataType": "guest",           // 테넌트가 정의한 데이터 타입
  "records": [
    {
      "id": "guest_001",
      "name": "홍길동",
      "affiliation": "ABC 회사",
      "phone": "010-1234-5678",
      "role": "참석자",
      "schedule": ["세션1", "세션2"]
    },
    {
      "id": "guest_002",
      "name": "김철수",
      ...
    }
  ],
  "metadata": {
    "source": "convention_db",
    "imported_at": "2024-11-01T10:00:00Z",
    "version": "v1"
  }
}
```

**Response:**
```json
{
  "success": true,
  "ingested_count": 2,
  "vector_count": 2,
  "job_id": "ingest_abc123_20241101_001"
}
```

### 1.2 데이터 스키마 등록

테넌트는 먼저 자신의 데이터 스키마를 등록해야 합니다:

```http
POST /v1/admin/tenants/{tenantId}/schemas
Content-Type: application/json
X-API-Key: {admin_api_key}

{
  "dataType": "guest",
  "displayName": "참석자",
  "fields": [
    {
      "name": "name",
      "type": "string",
      "searchable": true,
      "weight": 1.0
    },
    {
      "name": "affiliation",
      "type": "string",
      "searchable": true,
      "weight": 0.8
    },
    {
      "name": "schedule",
      "type": "array",
      "searchable": true,
      "weight": 0.9
    }
  ],
  "template": "참석자: {name}, 소속: {affiliation}, 일정: {schedule}"
}
```

**Template**: 벡터화할 때 사용할 텍스트 템플릿

### 1.3 처리 플로우

```
JSON Records
    ↓
Schema Validation (테넌트 스키마 확인)
    ↓
Template Rendering ("참석자: 홍길동, 소속: ABC 회사...")
    ↓
Chunking (필요 시 분할)
    ↓
Embedding (텍스트 → 벡터)
    ↓
Vector Store (메타데이터: {tenantId, dataType, recordId})
```

---

## 2. Track 2: Document Ingestion

### 2.1 API 정의

```http
POST /v1/tenants/{tenantId}/data/ingest/documents
Content-Type: multipart/form-data
X-API-Key: {tenant_api_key}

{
  "file": <binary>,
  "documentType": "regulation",     // 문서 타입 (테넌트 정의)
  "metadata": {
    "title": "행사 안내 문서",
    "category": "공지사항",
    "department": "총무부",
    "version": "1.0"
  }
}
```

**Response:**
```json
{
  "success": true,
  "document_id": "doc_abc123_001",
  "chunks_created": 15,
  "vector_count": 15,
  "processing_time_ms": 2500
}
```

### 2.2 지원 파일 형식

| 형식 | 파서 | 설명 |
|------|------|------|
| PDF | iText7 / PDFSharp | 텍스트 + 메타데이터 추출 |
| DOCX | DocX | Word 문서 파싱 |
| XLSX | EPPlus | Excel → 표 형태로 변환 |
| TXT/MD | Built-in | 직접 읽기 |
| HTML | HtmlAgilityPack | 웹 페이지 추출 |

### 2.3 문서 처리 파이프라인

```csharp
// Services/DocumentProcessingService.cs
public class DocumentProcessingService
{
    public async Task<DocumentProcessingResult> ProcessAsync(
        IFormFile file,
        int tenantId,
        DocumentMetadata metadata)
    {
        // 1. 파일 타입 감지
        var fileType = DetectFileType(file.FileName);

        // 2. 적절한 파서 선택
        IDocumentParser parser = _parserFactory.GetParser(fileType);

        // 3. 텍스트 추출
        var extractedText = await parser.ExtractTextAsync(file.OpenReadStream());

        // 4. 청킹 (1000자 단위, 200자 오버랩)
        var chunks = _chunkingService.ChunkText(
            extractedText,
            maxChunkSize: 1000,
            overlap: 200
        );

        // 5. 각 청크 임베딩
        var vectorDocuments = new List<VectorDocument>();
        foreach (var (chunk, index) in chunks.WithIndex())
        {
            var embedding = await _embeddingService.GenerateEmbeddingAsync(chunk);

            vectorDocuments.Add(new VectorDocument
            {
                TenantId = tenantId,
                Content = chunk,
                Embedding = embedding,
                Metadata = new
                {
                    documentId = metadata.DocumentId,
                    documentType = metadata.DocumentType,
                    chunkIndex = index,
                    title = metadata.Title,
                    category = metadata.Category,
                    department = metadata.Department
                }
            });
        }

        // 6. Vector Store에 저장
        await _vectorStore.AddDocumentsAsync(vectorDocuments);

        return new DocumentProcessingResult
        {
            ChunksCreated = chunks.Count,
            VectorCount = vectorDocuments.Count
        };
    }
}
```

---

## 3. Track 3: API Integration (Webhook / Pull)

### 3.1 Webhook Push (클라이언트 → 플랫폼)

클라이언트가 데이터 변경 시 플랫폼에 알림:

```http
POST /v1/webhooks/data-changed
Content-Type: application/json
X-Webhook-Secret: {tenant_webhook_secret}

{
  "tenantId": 1,
  "dataType": "guest",
  "action": "created",
  "recordId": "guest_003",
  "data": {
    "name": "이영희",
    "affiliation": "XYZ 회사"
  }
}
```

플랫폼이 자동으로 벡터화하여 저장

### 3.2 Scheduled Pull (플랫폼 → 클라이언트)

플랫폼이 주기적으로 클라이언트 API를 호출:

```yaml
# 테넌트 설정에 등록
apiIntegration:
  enabled: true
  pullSchedule: "0 */6 * * *"  # 6시간마다
  endpoints:
    - url: "https://convention-app.com/api/export/guests"
      method: GET
      headers:
        Authorization: "Bearer {client_api_token}"
      dataType: "guest"
```

---

## 4. Multi-tenant Vector Store 격리

### 4.1 메타데이터 구조

모든 벡터 문서는 다음 메타데이터를 포함:

```json
{
  "tenantId": 1,
  "dataType": "guest",
  "recordId": "guest_001",
  "source": "structured_data",
  "sourceId": "db_import_20241101",
  "category": "participant",
  "department": null,
  "createdAt": "2024-11-01T10:00:00Z",
  "customFields": {
    "affiliation": "ABC 회사",
    "role": "참석자"
  }
}
```

### 4.2 검색 시 격리 보장

```csharp
// Services/TenantVectorSearchService.cs
public async Task<List<VectorSearchResult>> SearchAsync(
    string query,
    int tenantId,
    SearchOptions? options = null)
{
    var queryEmbedding = await _embeddingService.GenerateEmbeddingAsync(query);

    // ✅ 항상 tenantId 필터 적용
    var filter = new Dictionary<string, object>
    {
        ["tenantId"] = tenantId
    };

    // 추가 필터 (옵션)
    if (options?.DataType != null)
    {
        filter["dataType"] = options.DataType;
    }

    if (options?.Category != null)
    {
        filter["category"] = options.Category;
    }

    if (options?.Department != null)
    {
        filter["department"] = options.Department;
    }

    // Vector Store 검색
    var results = await _vectorStore.SearchAsync(
        queryEmbedding,
        topK: options?.TopK ?? 5,
        filter: filter
    );

    return results;
}
```

---

## 5. 실제 사용 시나리오

### 시나리오 1: Convention 앱 초기 데이터 수집

#### Step 1: 스키마 등록
```bash
curl -X POST http://localhost:5101/v1/admin/tenants/1/schemas \
  -H "X-API-Key: admin_key" \
  -H "Content-Type: application/json" \
  -d '{
    "dataType": "guest",
    "fields": [
      {"name": "name", "searchable": true},
      {"name": "affiliation", "searchable": true},
      {"name": "schedule", "searchable": true}
    ],
    "template": "참석자: {name}, 소속: {affiliation}, 일정: {schedule}"
  }'
```

#### Step 2: DB 데이터 전송
```bash
curl -X POST http://localhost:5101/v1/tenants/1/data/ingest/structured \
  -H "X-API-Key: tenant_convention_test_key_12345" \
  -H "Content-Type: application/json" \
  -d '{
    "dataType": "guest",
    "records": [
      {"id": "1", "name": "홍길동", "affiliation": "ABC", "schedule": ["세션1"]},
      {"id": "2", "name": "김철수", "affiliation": "XYZ", "schedule": ["세션2"]}
    ]
  }'
```

#### Step 3: 문서 업로드 (공지사항 PDF)
```bash
curl -X POST http://localhost:5101/v1/tenants/1/data/ingest/documents \
  -H "X-API-Key: tenant_convention_test_key_12345" \
  -F "file=@notice.pdf" \
  -F "documentType=notice" \
  -F 'metadata={"title":"행사 안내","category":"공지사항"}'
```

#### Step 4: 챗봇 질문
```bash
curl -X POST http://localhost:5101/v1/chat/ask \
  -H "X-API-Key: tenant_convention_test_key_12345" \
  -d '{
    "question": "ABC 회사 직원은 누가 있어?",
    "metadata": {"domain": "convention"}
  }'
```

**응답**: RAG 검색 → "ABC 회사에서는 홍길동님이 참석하십니다."

---

### 시나리오 2: Hospital 앱 부서별 문서 관리

#### Step 1: 내과 진료 지침 업로드
```bash
curl -X POST http://localhost:5101/v1/tenants/2/data/ingest/documents \
  -H "X-API-Key: tenant_hospital_key" \
  -F "file=@internal_medicine_guidelines.pdf" \
  -F "documentType=medical_guideline" \
  -F 'metadata={"department":"내과","version":"2024.1"}'
```

#### Step 2: 외과 수술 매뉴얼 업로드
```bash
curl -X POST http://localhost:5101/v1/tenants/2/data/ingest/documents \
  -F "file=@surgery_manual.pdf" \
  -F 'metadata={"department":"외과","version":"2024.1"}'
```

#### Step 3: 부서별 검색
```bash
# 내과 관련 질문
curl -X POST http://localhost:5101/v1/chat/ask \
  -d '{
    "question": "당뇨병 환자 초기 진료 절차는?",
    "metadata": {
      "domain": "hospital",
      "filters": {"department": "내과"}
    }
  }'
```

**응답**: 내과 문서만 검색 → "당뇨병 환자의 초기 진료는..."

---

## 6. 데이터베이스 스키마

### 6.1 TenantDataSchema

```sql
CREATE TABLE TenantDataSchemas (
    Id INT PRIMARY KEY IDENTITY,
    TenantId INT NOT NULL,
    DataType NVARCHAR(50) NOT NULL,
    DisplayName NVARCHAR(100),
    FieldsJson NVARCHAR(MAX),  -- JSON 배열
    Template NVARCHAR(500),
    CreatedAt DATETIME2 DEFAULT GETUTCDATE(),
    FOREIGN KEY (TenantId) REFERENCES Tenants(Id),
    UNIQUE (TenantId, DataType)
);
```

### 6.2 VectorDocuments (Multi-tenant)

```sql
CREATE TABLE VectorDocuments (
    Id UNIQUEIDENTIFIER PRIMARY KEY DEFAULT NEWID(),
    TenantId INT NOT NULL,
    Content NVARCHAR(MAX),
    Embedding VARBINARY(MAX),  -- 벡터 값
    MetadataJson NVARCHAR(MAX),  -- JSON
    CreatedAt DATETIME2 DEFAULT GETUTCDATE(),
    FOREIGN KEY (TenantId) REFERENCES Tenants(Id),
    INDEX IX_Tenant (TenantId),
    INDEX IX_Tenant_CreatedAt (TenantId, CreatedAt DESC)
);
```

### 6.3 IngestionJobs (처리 이력)

```sql
CREATE TABLE IngestionJobs (
    Id INT PRIMARY KEY IDENTITY,
    TenantId INT NOT NULL,
    JobType NVARCHAR(20),  -- 'structured', 'document', 'webhook'
    Status NVARCHAR(20),   -- 'processing', 'completed', 'failed'
    RecordCount INT,
    VectorCount INT,
    ErrorMessage NVARCHAR(MAX),
    StartedAt DATETIME2,
    CompletedAt DATETIME2,
    FOREIGN KEY (TenantId) REFERENCES Tenants(Id)
);
```

---

## 7. 구현 우선순위

### Phase 1: Structured Data Ingestion (1-2주)
- [ ] Schema 등록 API
- [ ] Structured 데이터 수집 API
- [ ] 템플릿 기반 텍스트 생성
- [ ] 기본 Vector Store 저장

### Phase 2: Document Processing (1-2주)
- [ ] PDF 파서 통합
- [ ] 청킹 서비스
- [ ] 문서 업로드 API
- [ ] 메타데이터 태깅

### Phase 3: Multi-tenant Search (1주)
- [ ] 테넌트별 격리 검색
- [ ] 필터링 옵션
- [ ] RAG 통합

### Phase 4: API Integration (1주)
- [ ] Webhook 수신
- [ ] Scheduled Pull
- [ ] 자동 동기화

---

## 8. 핵심 장점

✅ **유연성**: 각 테넌트가 자신만의 데이터 스키마 정의
✅ **격리**: tenantId 필터로 완벽한 데이터 분리
✅ **확장성**: Structured + Document + API 모두 지원
✅ **자동화**: 템플릿 기반 자동 벡터화
✅ **메타데이터**: 세밀한 필터링 가능 (부서, 카테고리 등)

---

## 다음 단계

어떤 부분부터 구현하시겠습니까?

1. **Phase 1 시작**: Structured Data Ingestion API 구현
2. **Document Parser**: PDF/DOCX 파서 통합
3. **Vector Store**: Multi-tenant 격리 구현
4. **통합 테스트**: Convention 앱에서 실제 데이터 수집

원하시는 방향을 알려주시면 코드와 함께 진행하겠습니다!
