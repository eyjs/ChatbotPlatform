# 멀티테넌트 시나리오: 3개 회사 실제 구현

## 🏢 시나리오 개요

3개의 완전히 다른 회사가 ChatbotPlatform을 사용하는 시나리오입니다.

```
┌──────────────────────────────────────────────────────────────┐
│            ChatbotPlatform (localhost:5101)                  │
│                                                              │
│  ┌─────────────────────────────────────────────────────┐   │
│  │              Tenant Isolation Layer                  │   │
│  └──────┬──────────────────┬──────────────────┬────────┘   │
│         │                  │                  │             │
│    ┌────▼────┐        ┌────▼────┐       ┌────▼────┐       │
│    │Tenant 1 │        │Tenant 2 │       │Tenant 3 │       │
│    │OOO 주식  │        │ABC 병원 │       │XYZ 쇼핑몰│       │
│    └─────────┘        └─────────┘       └─────────┘       │
└──────────────────────────────────────────────────────────────┘
```

---

## 🏢 회사 1: OOO 주식회사 (행사 관리)

### 비즈니스: 기업 행사 관리
### 챗봇 용도: 행사 참석자 개인화 안내

**API Key:** `tenant_ooo_convention_key_abc123`

### 데이터 구조
```
OOO 주식회사
  └─> Convention: "2024 해외 워크샵"
       ├─> Guest: 홍길동 (개발팀장)
       │     ├─> 숙소: 1203호
       │     ├─> 식사: 채식
       │     └─> Schedule: 조식, 팀빌딩
       │
       ├─> Guest: 김철수 (영업대리)
       │     ├─> 숙소: 1204호
       │     └─> Schedule: 조식
       │
       └─> Notice: "체크인 안내"
```

### 사용자 시나리오
- **홍길동 (참석자):** "내 숙소는 어디야?"
- **홍길동:** "내 일정 알려줘"
- **김철수:** "오늘 조식은 어디서 해?"

---

## 🏥 회사 2: ABC 병원 (의료 기관)

### 비즈니스: 종합병원
### 챗봇 용도: 환자 상담 및 진료 안내

**API Key:** `tenant_abc_hospital_key_xyz789`

### 데이터 구조
```
ABC 병원
  └─> Department: 심장내과
       ├─> Doctor: 김의사 (전문의)
       │     └─> Schedule: 월수금 09:00-17:00
       │
       ├─> Patient: 박환자 (심장질환)
       │     ├─> 진료기록: 2024-11-01 심전도 검사
       │     ├─> 처방전: 혈압약 3개월분
       │     └─> 다음 예약: 2024-12-01 10:00
       │
       └─> Document: "심장질환 관리 매뉴얼.pdf"
```

### 사용자 시나리오
- **박환자:** "내 다음 진료 예약은 언제야?"
- **박환자:** "내가 복용 중인 약은 뭐지?"
- **일반 방문객:** "심장내과는 몇 층이야?"

---

## 🛒 회사 3: XYZ 쇼핑몰 (이커머스)

### 비즈니스: 온라인 쇼핑몰
### 챗봇 용도: 고객 지원 및 주문 안내

**API Key:** `tenant_xyz_shopping_key_def456`

### 데이터 구조
```
XYZ 쇼핑몰
  ├─> Customer: 이고객 (VIP)
  │     ├─> Order #1001: 노트북 (배송 중)
  │     ├─> Order #1002: 키보드 (배송 완료)
  │     └─> 적립금: 15,000원
  │
  ├─> Product: 게이밍 노트북
  │     ├─> 가격: 1,500,000원
  │     ├─> 재고: 5개
  │     └─> 리뷰: 4.8/5.0
  │
  └─> Document: "반품 정책.pdf", "배송 안내.json"
```

### 사용자 시나리오
- **이고객:** "내 주문 배송 상태 알려줘"
- **이고객:** "내 적립금은 얼마야?"
- **일반 고객:** "게이밍 노트북 추천해줘"

---

## 📝 Step 1: Tenant 생성 (데이터베이스)

### SQL 스크립트 실행

```sql
-- ===== Tenant 1: OOO 주식회사 =====
INSERT INTO Tenants (Name, Domain, ApiKey, CreatedAt, IsActive, SettingsJson, MetadataSchemaJson, LlmProvider, RequestsPerMinute, MaxTokensPerDay)
VALUES (
    'OOO 주식회사',
    'ooo_convention',
    'tenant_ooo_convention_key_abc123',
    GETDATE(),
    1,
    '{"defaultLanguage":"ko","defaultTemperature":0.7,"defaultTopK":5}',
    '{"domain":"convention","contextFields":["conventionId","guestId"]}',
    'llama3',
    120,
    1000000
);

-- ===== Tenant 2: ABC 병원 =====
INSERT INTO Tenants (Name, Domain, ApiKey, CreatedAt, IsActive, SettingsJson, MetadataSchemaJson, LlmProvider, RequestsPerMinute, MaxTokensPerDay)
VALUES (
    'ABC 병원',
    'abc_hospital',
    'tenant_abc_hospital_key_xyz789',
    GETDATE(),
    1,
    '{"defaultLanguage":"ko","defaultTemperature":0.5,"defaultTopK":3}',
    '{"domain":"hospital","contextFields":["departmentId","patientId","doctorId"]}',
    'llama3',
    100,
    500000
);

-- ===== Tenant 3: XYZ 쇼핑몰 =====
INSERT INTO Tenants (Name, Domain, ApiKey, CreatedAt, IsActive, SettingsJson, MetadataSchemaJson, LlmProvider, RequestsPerMinute, MaxTokensPerDay)
VALUES (
    'XYZ 쇼핑몰',
    'xyz_shopping',
    'tenant_xyz_shopping_key_def456',
    GETDATE(),
    1,
    '{"defaultLanguage":"ko","defaultTemperature":0.8,"defaultTopK":5}',
    '{"domain":"shopping","contextFields":["customerId","orderId","productId"]}',
    'llama3',
    200,
    2000000
);

-- 결과 확인
SELECT Id, Name, Domain, ApiKey, LlmProvider, RequestsPerMinute
FROM Tenants
ORDER BY Id;
```

**예상 결과:**
```
Id  Name          Domain           ApiKey                            RequestsPerMinute
1   OOO 주식회사   ooo_convention   tenant_ooo_convention_key_abc123  120
2   ABC 병원       abc_hospital     tenant_abc_hospital_key_xyz789    100
3   XYZ 쇼핑몰     xyz_shopping     tenant_xyz_shopping_key_def456    200
```

---

## 📊 Step 2: 데이터 인제스트

### 2-1. OOO 주식회사 (Convention 데이터)

```http
POST http://localhost:5101/api/convention-ingestion/ingest
X-API-Key: tenant_ooo_convention_key_abc123
Content-Type: application/json

{
  "conventionId": 1,
  "title": "2024 해외 워크샵",
  "startDate": "2024-11-10T00:00:00Z",
  "endDate": "2024-11-13T00:00:00Z",
  "location": "제주도 롯데호텔",
  "description": "연말 팀 빌딩 워크샵",
  "guests": [
    {
      "guestId": 101,
      "name": "홍길동",
      "phone": "010-1111-1111",
      "affiliation": "OOO 주식회사",
      "department": "개발팀",
      "position": "팀장",
      "email": "hong@ooo.com",
      "groupName": "A그룹",
      "attributes": {
        "room": "1203호",
        "meal": "채식",
        "tshirt": "XL"
      }
    },
    {
      "guestId": 102,
      "name": "김철수",
      "phone": "010-2222-2222",
      "affiliation": "OOO 주식회사",
      "department": "영업팀",
      "position": "대리",
      "groupName": "B그룹",
      "attributes": {
        "room": "1204호",
        "meal": "일반"
      }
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
      "description": "협업 강화 프로그램",
      "assignedGuestIds": [101]
    }
  ],
  "notices": [
    {
      "noticeId": 301,
      "title": "체크인 안내",
      "content": "호텔 체크인은 15:00부터 가능합니다. 프론트에서 명찰과 룸키를 수령하세요.",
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
  "conventionId": 1,
  "success": true,
  "entitiesCreated": 9,
  "relationshipsCreated": 14,
  "vectorsCreated": 18,
  "duration": 5.2
}
```

---

### 2-2. ABC 병원 (Hospital 데이터)

병원 도메인용 커스텀 인제스트 API 필요. 여기서는 JSON 문서로 대체:

```http
POST http://localhost:5101/api/documents/upload
X-API-Key: tenant_abc_hospital_key_xyz789
Content-Type: multipart/form-data

--boundary
Content-Disposition: form-data; name="file"; filename="hospital_data.json"
Content-Type: application/json

{
  "department": {
    "name": "심장내과",
    "floor": 3,
    "phone": "02-1234-5678"
  },
  "doctors": [
    {
      "id": 1,
      "name": "김의사",
      "specialty": "심장내과 전문의",
      "schedule": "월수금 09:00-17:00"
    }
  ],
  "patients": [
    {
      "id": 201,
      "name": "박환자",
      "diagnosis": "고혈압, 부정맥",
      "medications": ["혈압약 (아모디핀 5mg)", "항응고제"],
      "nextAppointment": "2024-12-01 10:00",
      "medicalRecords": [
        {
          "date": "2024-11-01",
          "procedure": "심전도 검사",
          "result": "부정맥 소견"
        }
      ]
    }
  ],
  "guidelines": [
    {
      "title": "심장질환 자가관리 가이드",
      "content": "1. 매일 혈압 측정\n2. 저염식 식단\n3. 규칙적인 운동\n4. 스트레스 관리"
    }
  ]
}

--boundary
Content-Disposition: form-data; name="category"

medical_data

--boundary
Content-Disposition: form-data; name="accessLevel"

private

--boundary
Content-Disposition: form-data; name="allowedUsers"

["patient_201"]

--boundary--
```

**추가: 병원 안내 문서 (공개)**
```http
POST http://localhost:5101/api/documents/upload
X-API-Key: tenant_abc_hospital_key_xyz789
Content-Type: multipart/form-data

--boundary
Content-Disposition: form-data; name="file"; filename="hospital_info.json"

{
  "name": "ABC 병원",
  "departments": [
    {
      "name": "심장내과",
      "floor": 3,
      "hours": "평일 09:00-18:00",
      "specialties": ["고혈압", "부정맥", "심근경색"]
    },
    {
      "name": "내과",
      "floor": 2,
      "hours": "평일 09:00-18:00"
    }
  ],
  "parking": "지하 1-3층, 시간당 2000원",
  "visiting_hours": "14:00-20:00"
}

--boundary
Content-Disposition: form-data; name="accessLevel"

public

--boundary--
```

---

### 2-3. XYZ 쇼핑몰 (Shopping 데이터)

```http
POST http://localhost:5101/api/documents/upload
X-API-Key: tenant_xyz_shopping_key_def456
Content-Type: multipart/form-data

--boundary
Content-Disposition: form-data; name="file"; filename="customer_data.json"

{
  "customer": {
    "id": 301,
    "name": "이고객",
    "tier": "VIP",
    "email": "lee@customer.com",
    "phone": "010-3333-3333",
    "points": 15000
  },
  "orders": [
    {
      "orderId": 1001,
      "orderDate": "2024-11-01",
      "product": "게이밍 노트북 RTX4070",
      "price": 1500000,
      "status": "배송 중",
      "trackingNumber": "12345678",
      "estimatedDelivery": "2024-11-05"
    },
    {
      "orderId": 1002,
      "orderDate": "2024-10-20",
      "product": "기계식 키보드",
      "price": 150000,
      "status": "배송 완료",
      "deliveredDate": "2024-10-23"
    }
  ]
}

--boundary
Content-Disposition: form-data; name="category"

customer_order

--boundary
Content-Disposition: form-data; name="accessLevel"

private

--boundary
Content-Disposition: form-data; name="allowedUsers"

["customer_301"]

--boundary--
```

**추가: 쇼핑몰 정책 (공개)**
```http
POST http://localhost:5101/api/documents/upload
X-API-Key: tenant_xyz_shopping_key_def456
Content-Type: multipart/form-data

--boundary
Content-Disposition: form-data; name="file"; filename="policies.json"

{
  "return_policy": {
    "title": "반품 정책",
    "content": "구매일로부터 7일 이내 반품 가능. 미개봉 제품에 한함.",
    "exceptions": ["전자제품은 14일", "세일 상품은 반품 불가"]
  },
  "shipping_info": {
    "title": "배송 안내",
    "standard": "2-3일 (무료배송 30,000원 이상)",
    "express": "익일배송 (3,000원 추가)",
    "tracking": "주문 후 12시간 이내 송장번호 발송"
  },
  "products": [
    {
      "name": "게이밍 노트북 RTX4070",
      "price": 1500000,
      "specs": "i7-13700H, RTX4070, 16GB RAM, 512GB SSD",
      "stock": 5,
      "rating": 4.8,
      "reviews": 127
    }
  ]
}

--boundary
Content-Disposition: form-data; name="accessLevel"

public

--boundary--
```

---

## 🧪 Step 3: 멀티테넌트 격리 테스트

### 테스트 1: 데이터 격리 확인

**시나리오:** OOO 주식회사 API Key로 ABC 병원 데이터 접근 시도 (실패해야 함)

```http
POST http://localhost:5101/v1/chat/stream
X-API-Key: tenant_ooo_convention_key_abc123
Content-Type: application/json

{
  "question": "박환자의 진료 기록 알려줘",
  "metadata": {
    "user": {
      "id": "guest_101"
    }
  }
}
```

**예상 결과:** ❌ "관련 정보를 찾을 수 없습니다" (다른 테넌트 데이터이므로)

---

### 테스트 2: 같은 이름, 다른 테넌트

**시나리오:** 3개 회사 모두 "홍길동"이라는 사용자가 있을 때

```sql
-- OOO 주식회사의 홍길동 (guest_101)
-- ABC 병원의 홍길동 (patient_202) - 추가 가정
-- XYZ 쇼핑몰의 홍길동 (customer_302) - 추가 가정
```

**Tenant 1 (OOO)에서 질문:**
```http
POST http://localhost:5101/v1/chat/stream
X-API-Key: tenant_ooo_convention_key_abc123

{
  "question": "홍길동 정보 알려줘",
  "metadata": {
    "user": { "id": "guest_101" }
  }
}
```

**응답:** ✅ OOO 주식회사의 홍길동 (개발팀장) 정보만 반환

**Tenant 2 (ABC)에서 같은 질문:**
```http
X-API-Key: tenant_abc_hospital_key_xyz789
```

**응답:** ✅ ABC 병원의 홍길동 (환자) 정보만 반환

→ **완전 격리 확인!**

---

## 💬 Step 4: 개인화 질문 시나리오

### 4-1. OOO 주식회사: 홍길동의 질문

```http
POST http://localhost:5101/v1/chat/stream
X-API-Key: tenant_ooo_convention_key_abc123
Content-Type: application/json

{
  "question": "내 숙소는 어디야?",
  "metadata": {
    "domain": "convention",
    "context_id": 1,
    "user": {
      "id": "guest_101",
      "role": "guest",
      "custom_fields": {
        "guest_id": 101,
        "name": "홍길동"
      }
    }
  }
}
```

**처리 흐름:**
1. Intent: PersonalData (개인 정보 질문)
2. Graph: `guest_101` → Properties → `room: "1203호"`
3. Vector: `allowedUsers=["guest_101"]` 필터
4. LLM: "홍길동님의 숙소는 1203호입니다."

**응답 (SSE):**
```
data: {"type":"token","content":"홍"}
data: {"type":"token","content":"길"}
data: {"type":"token","content":"동"}
data: {"type":"token","content":"님"}
data: {"type":"token","content":"의"}
data: {"type":"token","content":" 숙"}
data: {"type":"token","content":"소"}
data: {"type":"token","content":"는"}
data: {"type":"token","content":" "}
data: {"type":"token","content":"**"}
data: {"type":"token","content":"1203"}
data: {"type":"token","content":"호"}
data: {"type":"token","content":"**"}
data: {"type":"token","content":"입"}
data: {"type":"token","content":"니"}
data: {"type":"token","content":"다"}
data: {"type":"token","content":"."}
data: {"type":"done","content":{...}}
```

---

### 4-2. ABC 병원: 박환자의 질문

```http
POST http://localhost:5101/v1/chat/stream
X-API-Key: tenant_abc_hospital_key_xyz789
Content-Type: application/json

{
  "question": "내 다음 진료 예약은 언제야?",
  "metadata": {
    "domain": "hospital",
    "user": {
      "id": "patient_201",
      "role": "patient",
      "custom_fields": {
        "patient_id": 201,
        "name": "박환자"
      }
    }
  }
}
```

**처리:**
1. Intent: PersonalData
2. Vector Search: `allowedUsers=["patient_201"]` 필터
3. 결과: "nextAppointment": "2024-12-01 10:00"
4. LLM: "박환자님의 다음 진료 예약은 2024년 12월 1일 오전 10시입니다."

---

### 4-3. XYZ 쇼핑몰: 이고객의 질문

```http
POST http://localhost:5101/v1/chat/stream
X-API-Key: tenant_xyz_shopping_key_def456
Content-Type: application/json

{
  "question": "내 주문 배송 상태 알려줘",
  "metadata": {
    "domain": "shopping",
    "user": {
      "id": "customer_301",
      "role": "customer",
      "custom_fields": {
        "customer_id": 301,
        "name": "이고객"
      }
    }
  }
}
```

**처리:**
1. Intent: PersonalData
2. Vector Search: `allowedUsers=["customer_301"]` 필터
3. 결과: Order #1001 (배송 중), Order #1002 (배송 완료)
4. LLM: "이고객님의 주문 현황입니다:\n1. 게이밍 노트북 (주문번호 1001) - 배송 중\n2. 기계식 키보드 (주문번호 1002) - 배송 완료"

---

## 📊 Step 5: 공개 정보 질문 (일반 고객)

### 5-1. OOO 주식회사: 인증되지 않은 사용자

```http
POST http://localhost:5101/v1/chat/stream
X-API-Key: tenant_ooo_convention_key_abc123

{
  "question": "체크인은 언제부터 가능해?",
  "metadata": {
    "domain": "convention"
  }
}
```

**처리:**
1. Intent: DocumentSearch
2. Vector Search: `accessLevel="public"` 필터
3. 결과: Notice "체크인 안내"
4. LLM: "호텔 체크인은 15:00부터 가능합니다."

→ ✅ **공개 정보는 인증 없이 접근 가능**

---

### 5-2. ABC 병원: 방문객 질문

```http
POST http://localhost:5101/v1/chat/stream
X-API-Key: tenant_abc_hospital_key_xyz789

{
  "question": "심장내과는 몇 층이야?",
  "metadata": {
    "domain": "hospital"
  }
}
```

**처리:**
1. Intent: General
2. Vector Search: `accessLevel="public"` (병원 안내 정보)
3. 결과: "심장내과, floor: 3"
4. LLM: "심장내과는 3층에 있습니다."

---

### 5-3. XYZ 쇼핑몰: 상품 문의

```http
POST http://localhost:5101/v1/chat/stream
X-API-Key: tenant_xyz_shopping_key_def456

{
  "question": "게이밍 노트북 추천해줘",
  "metadata": {
    "domain": "shopping"
  }
}
```

**처리:**
1. Intent: DocumentSearch
2. Vector Search: `accessLevel="public"` (상품 정보)
3. 결과: "게이밍 노트북 RTX4070, 가격 1,500,000원"
4. LLM: "게이밍 노트북 RTX4070을 추천드립니다. 가격은 150만원이며, i7-13700H CPU와 RTX4070 GPU가 탑재되어 있습니다. 고객 평점 4.8/5.0입니다."

---

## 🔍 Step 6: 크로스 테넌트 테스트

### 테스트: 잘못된 API Key 사용

```http
POST http://localhost:5101/v1/chat/stream
X-API-Key: INVALID_KEY_12345

{
  "question": "테스트"
}
```

**응답:** ❌ 403 Forbidden
```json
{
  "error": "Invalid or inactive API Key"
}
```

---

### 테스트: Tenant A의 키로 Tenant B 데이터 접근

```http
POST http://localhost:5101/v1/chat/stream
X-API-Key: tenant_ooo_convention_key_abc123

{
  "question": "박환자의 진료 기록",
  "metadata": {
    "domain": "convention"
  }
}
```

**응답:** ✅ 200 OK (하지만 데이터 없음)
```
"죄송합니다. 관련 정보를 찾을 수 없습니다."
```

→ **Vector Store의 tenantId 필터가 자동으로 격리**

---

## 📈 Step 7: 통계 및 모니터링

### 각 Tenant별 사용량 확인

```sql
-- Tenant별 Entity 수
SELECT t.Name, COUNT(e.Id) as EntityCount
FROM Tenants t
LEFT JOIN GraphEntities e ON t.Id = e.TenantId
GROUP BY t.Name;

-- Tenant별 Relationship 수
SELECT t.Name, COUNT(r.Id) as RelationshipCount
FROM Tenants t
LEFT JOIN GraphRelationships r ON t.Id = r.TenantId
GROUP BY t.Name;

-- Tenant별 Ingestion Job 이력
SELECT t.Name, ij.JobType, ij.Status, ij.RecordCount, ij.VectorCount, ij.StartedAt
FROM Tenants t
LEFT JOIN IngestionJobs ij ON t.Id = ij.TenantId
ORDER BY ij.StartedAt DESC;
```

**예상 결과:**
```
Name           EntityCount  RelationshipCount
OOO 주식회사    9            14
ABC 병원        3            5
XYZ 쇼핑몰      4            6
```

---

## ✅ 검증 체크리스트

### 멀티테넌트 격리
- [x] 각 Tenant는 고유한 API Key 보유
- [x] Tenant A의 키로 Tenant B 데이터 접근 불가
- [x] Graph Entity에 tenantId 자동 필터링
- [x] Vector Store에 tenantId 자동 필터링

### 개인화 검색
- [x] Private 데이터는 `allowedUsers` 필터 적용
- [x] Public 데이터는 모든 사용자 접근 가능
- [x] 같은 이름의 사용자도 Tenant별로 구분

### RAG 정확도
- [x] 개인 정보 질문 → Graph 탐색 우선
- [x] 문서 검색 질문 → Vector 검색 우선
- [x] Hybrid 질문 → Graph + Vector 병합

### SSE 스트리밍
- [x] 실시간 토큰 스트리밍
- [x] Start/Token/Done 이벤트 전송
- [x] 에러 처리

---

## 🎯 결론

**3개의 완전히 다른 회사가 하나의 ChatbotPlatform을 사용하면서:**

1. ✅ 데이터 완전 격리
2. ✅ API Key 기반 인증
3. ✅ 개인화된 검색 결과
4. ✅ 도메인별 최적화된 응답
5. ✅ 확장 가능한 아키텍처

**각 회사는 마치 전용 시스템을 사용하는 것처럼 독립적으로 운영되지만,**
**실제로는 하나의 플랫폼에서 효율적으로 관리됩니다!**

---

## 🚀 실행 가이드

```bash
# 1. DB 마이그레이션
cd ChatbotPlatform
dotnet ef database update

# 2. Tenant 생성 (위 SQL 스크립트 실행)
sqlcmd -S (localdb)\mssqllocaldb -d ChatbotPlatform -i setup_tenants.sql

# 3. 서버 실행
dotnet run

# 4. Swagger UI에서 테스트
http://localhost:5101/swagger

# 5. 각 Tenant별 데이터 인제스트
# (위의 HTTP 요청 실행)

# 6. 챗봇 질문 테스트
# (위의 SSE 요청 실행)
```

---

**작성일:** 2024-11-02
**시나리오:** 멀티테넌트 실제 구현
