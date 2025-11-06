# 확장 가능한 멀티테넌트 아키�ecture (50-100개 회사 대응)

## 🚨 기존 설계의 문제점

### Anti-Pattern: 데이터 복제 저장
```
❌ 잘못된 방식 (현재):
Convention App → JSON → ChatbotPlatform → GraphEntity 저장

문제점:
- 50개 회사 × 1000명 = 50,000개 레코드
- 원본 데이터 변경 시 동기화 필요
- 스토리지 비용 2배
- 일관성 보장 불가
```

---

## ✅ 올바른 설계: Data Federation

### 핵심 원칙
> **ChatbotPlatform은 데이터를 복사하지 않고, 각 Tenant의 원본 시스템을 실시간 조회**

```
┌─────────────────────────────────────────────────────────┐
│           ChatbotPlatform (SaaS Platform)               │
│                                                         │
│  ┌─────────────────────────────────────────────────┐   │
│  │     Tenant Registry (메타데이터만 관리)          │   │
│  │  ┌──────────┬──────────┬──────────────────┐     │   │
│  │  │ TenantId │ Name     │ DataConnector    │     │   │
│  │  ├──────────┼──────────┼──────────────────┤     │   │
│  │  │ 1        │ OOO 주식 │ REST API         │     │   │
│  │  │ 2        │ ABC 병원 │ SQL Connection   │     │   │
│  │  │ 3        │ XYZ 쇼핑 │ GraphQL          │     │   │
│  │  └──────────┴──────────┴──────────────────┘     │   │
│  └─────────────────────────────────────────────────┘   │
│                                                         │
│  ┌─────────────────────────────────────────────────┐   │
│  │     Vector Store (임베딩 + 참조 ID만)           │   │
│  │  [embedding] + {tenantId, sourceId: "guest_101"}│   │
│  └─────────────────────────────────────────────────┘   │
└─────────────────────────────────────────────────────────┘
           │             │             │
           ▼             ▼             ▼
    ┌───────────┐ ┌───────────┐ ┌───────────┐
    │ OOO 주식  │ │ ABC 병원  │ │ XYZ 쇼핑  │
    │ (원본 DB) │ │ (원본 DB) │ │ (원본 DB) │
    └───────────┘ └───────────┘ └───────────┘
```

---

## 🏗️ 구현 설계

### 1. Tenant 테이블 구조 변경

```csharp
public class Tenant
{
    public int Id { get; set; }
    public string Name { get; set; }
    public string ApiKey { get; set; }

    // ✅ 데이터 소스 커넥터 정보
    public string DataConnectorType { get; set; }  // "REST_API", "SQL", "GraphQL"
    public string DataConnectorConfig { get; set; } // JSON 설정

    // 예시:
    // DataConnectorConfig = {
    //   "type": "REST_API",
    //   "baseUrl": "https://convention-app.ooo.com/api",
    //   "authToken": "Bearer ...",
    //   "endpoints": {
    //     "getGuest": "/guests/{id}",
    //     "getSchedule": "/schedules/{id}"
    //   }
    // }
}
```

### 2. Data Connector 인터페이스

```csharp
public interface IDataConnector
{
    Task<object> FetchEntityAsync(string entityType, string entityId);
    Task<List<object>> QueryEntitiesAsync(string entityType, Dictionary<string, object> filters);
}

// REST API Connector
public class RestApiConnector : IDataConnector
{
    private readonly string _baseUrl;
    private readonly string _authToken;

    public async Task<object> FetchEntityAsync(string entityType, string entityId)
    {
        // GET https://convention-app.ooo.com/api/guests/101
        var response = await _httpClient.GetAsync($"{_baseUrl}/{entityType}s/{entityId}");
        return await response.Content.ReadFromJsonAsync<object>();
    }
}

// SQL Connector
public class SqlConnector : IDataConnector
{
    private readonly string _connectionString;

    public async Task<object> FetchEntityAsync(string entityType, string entityId)
    {
        // SELECT * FROM Guests WHERE Id = 101
        using var connection = new SqlConnection(_connectionString);
        return await connection.QuerySingleAsync(
            $"SELECT * FROM {entityType}s WHERE Id = @Id",
            new { Id = entityId }
        );
    }
}

// GraphQL Connector
public class GraphQlConnector : IDataConnector
{
    // GraphQL 쿼리 실행
}
```

### 3. Connector Factory

```csharp
public class DataConnectorFactory
{
    public IDataConnector CreateConnector(Tenant tenant)
    {
        var config = JsonSerializer.Deserialize<DataConnectorConfig>(tenant.DataConnectorConfig);

        return config.Type switch
        {
            "REST_API" => new RestApiConnector(config.BaseUrl, config.AuthToken),
            "SQL" => new SqlConnector(config.ConnectionString),
            "GraphQL" => new GraphQlConnector(config.Endpoint, config.Schema),
            _ => throw new NotSupportedException($"Connector type {config.Type} not supported")
        };
    }
}
```

---

## 🔄 쿼리 처리 흐름 (Federation)

### 시나리오: "내 숙소는 어디야?"

```
1. User Query
   └─> "내 숙소는 어디야?" (tenantId=1, userId="guest_101")

2. Intent Classification
   └─> "personal_info" → Knowledge Graph 필요

3. Vector Search (참조 ID만 검색)
   └─> Query: "숙소 배정"
       └─> Result: {
             embedding: [...],
             metadata: {
               tenantId: 1,
               entityType: "GUEST",
               sourceId: "guest_101"  // ✅ 원본 시스템의 ID
             }
           }

4. ✅ Runtime Data Fetch (Federation)
   var connector = _connectorFactory.CreateConnector(tenant);
   var guestData = await connector.FetchEntityAsync("GUEST", "guest_101");

   // GET https://convention-app.ooo.com/api/guests/101
   // Response: {
   //   "id": 101,
   //   "name": "홍길동",
   //   "room": "1203호",
   //   "meal": "채식"
   // }

5. LLM Response Generation
   └─> Context: guestData.room = "1203호"
       └─> Output: "홍길동님의 숙소는 **1203호**입니다."
```

**핵심:**
- Vector Store에는 "guest_101이 숙소와 관련있다"는 정보만 저장
- 실제 "1203호"라는 데이터는 쿼리 시점에 원본 시스템에서 fetch
- **데이터 중복 없음, 항상 최신 정보**

---

## 📊 Vector Store 데이터 구조 변경

### Before (현재 설계 - 잘못됨)
```json
{
  "content": "홍길동님의 숙소는 1203호입니다. 체크인은 15시부터 가능합니다.",
  "embedding": [0.123, 0.456, ...],
  "metadata": {
    "tenantId": 1,
    "entityType": "GUEST",
    "accessLevel": "private",
    "allowedUsers": ["guest_101"]
  }
}
```
❌ 문제: "1203호"를 Vector Store에 하드코딩 → 변경 시 재인제스트 필요

### After (개선 - Federation)
```json
{
  "content": "홍길동님의 숙소 배정 정보",  // 추상적 설명만
  "embedding": [0.123, 0.456, ...],
  "metadata": {
    "tenantId": 1,
    "entityType": "GUEST",
    "sourceId": "guest_101",  // ✅ 원본 시스템 참조 ID
    "sourceSystem": "convention_api",
    "dataPath": "attributes.room",  // JSON path to room data
    "accessLevel": "private"
  }
}
```
✅ 개선: Vector Store는 "색인"만 제공, 실제 데이터는 런타임 fetch

---

## 🚀 인제스트 프로세스 변경

### Before (데이터 복제)
```
Convention App → JSON payload with data → ChatbotPlatform
  → GraphEntity에 전체 데이터 저장
  → Vector Store에 전체 데이터 임베딩
```

### After (메타데이터만 색인)
```
1. Convention App → Schema mapping 전송
   {
     "entities": [
       {
         "type": "GUEST",
         "source": "/api/guests",
         "fields": ["id", "name", "room", "meal"],
         "indexFields": ["name", "room"]  // 검색 대상 필드
       }
     ]
   }

2. ChatbotPlatform → 샘플 데이터로 임베딩 생성
   - "홍길동 guest 숙소 배정" → embedding 생성
   - Vector Store에 저장: { embedding, sourceId: "template_guest" }

3. Query 시점 → Connector로 실제 데이터 fetch
```

---

## 🎯 Convention App 통합 변경

### 기존 방식 (Webhook - 데이터 Push)
```
❌ Convention App → 게스트 생성 → Webhook → ChatbotPlatform
   → GraphEntity INSERT
   → 데이터 복제
```

### 개선 방식 (Connector - 데이터 Pull)
```
✅ ChatbotPlatform → Connector → Convention App API 호출
   → 실시간 데이터 조회
   → 중복 없음
```

**Convention App 필요 작업:**
```csharp
// 기존 기능 유지, API 엔드포인트만 추가

[HttpGet("api/guests/{id}")]
public async Task<Guest> GetGuest(int id)
{
    return await _context.Guests
        .Include(g => g.GuestAttributes)
        .Include(g => g.Schedules)
        .FirstOrDefaultAsync(g => g.GuestId == id);
}

[HttpGet("api/schedules/{id}")]
public async Task<Schedule> GetSchedule(int id) { ... }
```

---

## 💾 데이터 캐싱 전략

### 문제: 매번 원본 시스템 호출은 느림
```
User Query → Vector Search → Fetch from source (100ms)
           → Vector Search → Fetch from source (100ms)  // 중복 호출
```

### 해결: Redis 캐싱
```csharp
public class CachedDataConnector : IDataConnector
{
    private readonly IDataConnector _innerConnector;
    private readonly IDistributedCache _cache;

    public async Task<object> FetchEntityAsync(string entityType, string entityId)
    {
        var cacheKey = $"tenant_{_tenantId}:{entityType}:{entityId}";

        // 1. Redis 캐시 확인
        var cached = await _cache.GetStringAsync(cacheKey);
        if (cached != null)
            return JsonSerializer.Deserialize<object>(cached);

        // 2. 원본 시스템에서 fetch
        var data = await _innerConnector.FetchEntityAsync(entityType, entityId);

        // 3. Redis에 캐싱 (TTL: 10분)
        await _cache.SetStringAsync(cacheKey, JsonSerializer.Serialize(data),
            new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10) });

        return data;
    }
}
```

**성능:**
- First query: 100ms (원본 시스템)
- Cached queries: 5ms (Redis)
- Cache invalidation: Convention App에서 데이터 변경 시 Redis key 삭제

---

## 📈 확장성 비교

### 기존 설계 (데이터 복제)
| 회사 수 | GraphEntity 레코드 | 스토리지 | 동기화 비용 |
|---------|-------------------|---------|------------|
| 3개     | 15,000            | 100MB   | 낮음       |
| 10개    | 50,000            | 350MB   | 중간       |
| 50개    | 250,000           | 1.8GB   | 높음       |
| 100개   | 500,000           | 3.5GB   | 매우 높음  |

### 개선된 설계 (Federation)
| 회사 수 | Vector Store 레코드 | 스토리지 | 동기화 비용 |
|---------|---------------------|---------|------------|
| 3개     | 300 (메타데이터)     | 5MB     | 없음       |
| 10개    | 1,000               | 15MB    | 없음       |
| 50개    | 5,000               | 75MB    | 없음       |
| 100개   | 10,000              | 150MB   | 없음       |

**결론:**
- 100개 회사: 3.5GB → 150MB (95% 절감)
- 동기화 문제 완전 해결
- 항상 최신 데이터 보장

---

## 🔧 마이그레이션 계획

### Phase 1: Connector 인프라 구축
1. `IDataConnector` 인터페이스 정의
2. `RestApiConnector`, `SqlConnector` 구현
3. `DataConnectorFactory` 구현
4. Tenant 테이블에 `DataConnectorConfig` 추가

### Phase 2: Vector Store 메타데이터 모드
1. Vector Store 데이터 구조 변경 (content → sourceId)
2. Embedding 생성 시 추상적 설명만 사용
3. 검색 결과에서 sourceId 추출

### Phase 3: Runtime Federation
1. Query 처리 로직에 Connector 통합
2. Redis 캐싱 레이어 추가
3. Convention App API 엔드포인트 추가

### Phase 4: 기존 데이터 마이그레이션
1. GraphEntity 데이터 → Vector Store metadata로 변환
2. Convention App 연결 테스트
3. 점진적 롤아웃 (Tenant별)

---

## ✅ 최종 아키텍처

```
┌──────────────────────────────────────────────────────────┐
│         ChatbotPlatform (Lightweight Orchestrator)       │
│                                                          │
│  ┌────────────────┐      ┌──────────────────────┐      │
│  │ Vector Store   │      │ Tenant Connectors    │      │
│  │ (색인만)       │      │ (메타데이터만)       │      │
│  │                │      │                      │      │
│  │ [embedding]    │      │ REST API Connector   │      │
│  │ + sourceId     │      │ SQL Connector        │      │
│  │                │      │ GraphQL Connector    │      │
│  └────────────────┘      └──────────────────────┘      │
│                                                          │
│  ┌──────────────────────────────────────────────────┐   │
│  │           Redis Cache (10분 TTL)                 │   │
│  └──────────────────────────────────────────────────┘   │
└──────────────────────────────────────────────────────────┘
              │                  │                  │
              ▼                  ▼                  ▼
       ┌───────────┐      ┌───────────┐     ┌───────────┐
       │ OOO 주식  │      │ ABC 병원  │     │ XYZ 쇼핑  │
       │ (원본)    │      │ (원본)    │     │ (원본)    │
       │ REST API  │      │ SQL DB    │     │ GraphQL   │
       └───────────┘      └───────────┘     └───────────┘
```

**특징:**
- ChatbotPlatform: 10MB (메타데이터만)
- 각 Tenant: 자체 DB 유지 (변경 없음)
- 확장성: 1000개 회사도 문제없음
- 동기화: 필요없음 (항상 최신)

---

## 🎯 결론

### 기존 설계 (POC 용)
- ✅ 3-5개 회사 데모에 적합
- ❌ 50개 이상 확장 불가능
- ❌ 데이터 중복 및 동기화 문제

### 개선된 설계 (Production 용)
- ✅ 1000개 회사 확장 가능
- ✅ 데이터 중복 없음
- ✅ 항상 최신 데이터
- ✅ 각 Tenant는 자체 시스템 유지

**권장사항:**
- POC 단계: 기존 설계 유지 (빠른 검증)
- Production: Federation 패턴으로 리팩토링

**개발 우선순위:**
1. Phase 1: Connector 인프라 (1주)
2. Phase 2: Vector Store 개선 (3일)
3. Phase 3: Runtime Federation (1주)
4. Phase 4: 마이그레이션 (2주)

**Total: 4-5주로 Production-ready 멀티테넌트 SaaS 완성**
