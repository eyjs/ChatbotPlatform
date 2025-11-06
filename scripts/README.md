# 멀티테넌트 시나리오 실행 가이드

## 🎯 목표

3개의 다른 회사(OOO 주식회사, ABC 병원, XYZ 쇼핑몰)가 하나의 ChatbotPlatform을 사용하는 시나리오를 실제로 실행합니다.

---

## 📋 사전 준비

### 1. 데이터베이스 설정

```bash
# ChatbotPlatform 디렉토리로 이동
cd D:\study\새 폴더\convention\ChatbotPlatform

# 데이터베이스 마이그레이션 (이미 되어 있으면 스킵)
dotnet ef database update
```

### 2. Tenant 생성

```bash
# SQL Server Management Studio 또는 sqlcmd로 실행
sqlcmd -S (localdb)\mssqllocaldb -d ChatbotPlatform -i scripts/setup_3_tenants.sql
```

또는 Visual Studio에서:
1. View → SQL Server Object Explorer
2. (localdb)\mssqllocaldb → Databases → ChatbotPlatform 우클릭 → New Query
3. `scripts/setup_3_tenants.sql` 내용 복사 → 실행 (F5)

**예상 결과:**
```
✅ Tenant 1: OOO 주식회사 생성 완료
✅ Tenant 2: ABC 병원 생성 완료
✅ Tenant 3: XYZ 쇼핑몰 생성 완료

Id  Name          Domain           ApiKey
1   OOO 주식회사   ooo_convention   tenant_ooo_convention_key_abc123
2   ABC 병원       abc_hospital     tenant_abc_hospital_key_xyz789
3   XYZ 쇼핑몰     xyz_shopping     tenant_xyz_shopping_key_def456
```

---

## 🚀 서버 실행

### 터미널 1: ChatbotPlatform 실행

```bash
cd D:\study\새 폴더\convention\ChatbotPlatform
dotnet run
```

**실행 확인:**
```
info: Microsoft.Hosting.Lifetime[14]
      Now listening on: http://localhost:5101
```

### 브라우저: Swagger UI 접속

```
http://localhost:5101/swagger
```

---

## 📊 데이터 인제스트

### Option 1: PowerShell 스크립트 (자동)

```powershell
cd D:\study\새 폴더\convention\ChatbotPlatform\scripts
.\test_scenario.ps1
```

**예상 출력:**
```
[Step 1] 서버 상태 확인...
✅ 서버 정상 작동: healthy

[Step 2] Tenant 1 (OOO 주식회사) - Convention 데이터 인제스트
✅ OOO 주식회사 데이터 인제스트 성공
   - Entities: 9
   - Relationships: 14
   - Vectors: 18
   - Duration: 5.2초

...
```

### Option 2: Swagger UI (수동)

#### Tenant 1: OOO 주식회사

1. Swagger UI에서 `POST /api/convention-ingestion/ingest` 선택
2. "Try it out" 클릭
3. X-API-Key 입력: `tenant_ooo_convention_key_abc123`
4. Request body에 `sample_data/tenant1_ooo_convention.json` 내용 붙여넣기
5. "Execute" 클릭

**응답 예시:**
```json
{
  "success": true,
  "entitiesCreated": 9,
  "relationshipsCreated": 14,
  "vectorsCreated": 18,
  "duration": 5.2
}
```

#### Tenant 2: ABC 병원

1. `POST /api/documents/upload` 선택
2. X-API-Key: `tenant_abc_hospital_key_xyz789`
3. file: `sample_data/tenant2_abc_hospital.json` 선택
4. category: `medical_data`
5. accessLevel: `public`
6. "Execute"

#### Tenant 3: XYZ 쇼핑몰

1. `POST /api/documents/upload` 선택
2. X-API-Key: `tenant_xyz_shopping_key_def456`
3. file: `sample_data/tenant3_xyz_shopping.json` 선택
4. category: `customer_order`
5. accessLevel: `public`
6. "Execute"

---

## 💬 챗봇 질문 테스트

### Tenant 1: OOO 주식회사 - 홍길동의 질문

**Swagger UI: POST /v1/chat/stream**

```
X-API-Key: tenant_ooo_convention_key_abc123
```

```json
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

**예상 응답 (SSE Stream):**
```
data: {"type":"start","content":{...}}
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
data: [DONE]
```

**렌더링 결과:**
```
홍길동님의 숙소는 **1203호**입니다.
```

---

### Tenant 1: 일정 질문

```json
{
  "question": "내 일정 알려줘",
  "metadata": {
    "user": {
      "id": "guest_101"
    }
  }
}
```

**예상 응답:**
```
홍길동님의 일정은 다음과 같습니다:

1. **조식** (11/10 07:30-09:00)
   - 장소: 호텔 레스토랑 1층

2. **팀 빌딩 워크샵** (11/10 10:00-12:00)
   - 장소: 컨퍼런스홀 A

3. **점심 식사** (11/10 12:00-13:30)
   - 장소: 호텔 레스토랑 2층

4. **자유 시간** (11/10 16:00-18:00)

5. **저녁 만찬** (11/10 18:30-21:00)
   - 장소: 호텔 루프탑 레스토랑
```

---

### Tenant 2: ABC 병원 - 일반 방문객 질문

```
X-API-Key: tenant_abc_hospital_key_xyz789
```

```json
{
  "question": "심장내과는 몇 층이야?",
  "metadata": {
    "domain": "hospital"
  }
}
```

**예상 응답:**
```
심장내과는 3층에 있습니다. 진료 시간은 평일 09:00-18:00, 토요일 09:00-13:00입니다.
```

---

### Tenant 3: XYZ 쇼핑몰 - 이고객의 질문

```
X-API-Key: tenant_xyz_shopping_key_def456
```

```json
{
  "question": "내 주문 배송 상태 알려줘",
  "metadata": {
    "domain": "shopping",
    "user": {
      "id": "customer_301"
    }
  }
}
```

**예상 응답:**
```
이고객님의 주문 현황입니다:

1. **주문 #1001 - 게이밍 노트북 RTX4070**
   - 상태: 배송 중
   - 송장번호: 12345678
   - 예상 도착: 2024-11-05

2. **주문 #1002 - 기계식 키보드 청축**
   - 상태: 배송 완료
   - 배송 완료일: 2024-10-23
```

---

## 🔍 격리 테스트

### 테스트 1: 잘못된 API Key

```
X-API-Key: INVALID_KEY
```

```json
{
  "question": "테스트"
}
```

**예상 응답:** ❌ 403 Forbidden
```json
{
  "error": "Invalid or inactive API Key"
}
```

---

### 테스트 2: Tenant A의 키로 Tenant B 데이터 접근

```
X-API-Key: tenant_ooo_convention_key_abc123
```

```json
{
  "question": "박환자의 진료 기록 알려줘",
  "metadata": {
    "domain": "convention"
  }
}
```

**예상 응답:** ✅ 200 OK (하지만 데이터 없음)
```
죄송합니다. 관련 정보를 찾을 수 없습니다.
```

→ **Vector Store의 tenantId 필터가 자동으로 격리함**

---

## 📈 데이터 확인 (SQL)

### Tenant별 Entity 수

```sql
SELECT t.Name, COUNT(e.Id) as EntityCount
FROM Tenants t
LEFT JOIN GraphEntities e ON t.Id = e.TenantId
GROUP BY t.Name;
```

**예상 결과:**
```
Name           EntityCount
OOO 주식회사    9
ABC 병원        0  (JSON 업로드는 Entity 없음)
XYZ 쇼핑몰      0  (JSON 업로드는 Entity 없음)
```

### Tenant별 Ingestion Job 이력

```sql
SELECT t.Name, ij.JobType, ij.Status, ij.RecordCount, ij.VectorCount
FROM Tenants t
LEFT JOIN IngestionJobs ij ON t.Id = ij.TenantId
ORDER BY ij.StartedAt DESC;
```

---

## ✅ 검증 체크리스트

- [ ] 3개 Tenant가 DB에 생성됨
- [ ] Tenant 1 Convention 데이터 인제스트 성공
- [ ] Tenant 2 Hospital JSON 업로드 성공
- [ ] Tenant 3 Shopping JSON 업로드 성공
- [ ] Tenant 1로 홍길동 개인 정보 접근 가능
- [ ] Tenant 1로 Tenant 2 데이터 접근 불가 (격리 확인)
- [ ] SSE 스트리밍 정상 작동
- [ ] 잘못된 API Key로 접근 차단됨

---

## 🎯 결론

**3개의 완전히 다른 회사가 하나의 플랫폼을 사용하면서:**

✅ 데이터 완전 격리
✅ API Key 기반 인증
✅ 개인화된 검색
✅ 독립적인 운영

**멀티테넌트 SaaS 시스템 완성!**

---

## 🐛 트러블슈팅

### 1. "서버에 연결할 수 없습니다"

**해결:**
```bash
cd D:\study\새 폴더\convention\ChatbotPlatform
dotnet run
```

### 2. "Tenant not found"

**해결:** SQL 스크립트 재실행
```bash
sqlcmd -S (localdb)\mssqllocaldb -d ChatbotPlatform -i scripts/setup_3_tenants.sql
```

### 3. "Vector Store에 데이터가 없음"

**원인:** InMemoryVectorStore는 재시작 시 데이터 소실
**해결:** 서버 재시작 후 데이터 재인제스트

### 4. JSON 파일 업로드 실패

**원인:** PowerShell multipart/form-data 처리 한계
**해결:** Swagger UI 사용 또는 Postman 사용
