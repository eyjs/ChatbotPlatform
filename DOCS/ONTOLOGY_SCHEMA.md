# 온톨로지 스키마 설계

## 계층 구조 (Hierarchical Ontology)

```
┌─────────────────────────────────────────────────────────────┐
│                       Tenant (고객사)                        │
│                    TenantId: "tenant_123"                   │
└────────────┬────────────────────────────────┬───────────────┘
             │                                 │
             ▼                                 ▼
  ┌──────────────────────┐          ┌──────────────────────┐
  │   Department (부서)   │          │    User (사용자)      │
  │  DepartmentId: "HR"   │          │  UserId: "user_456"  │
  └──────┬───────────────┘          └──────┬───────────────┘
         │                                  │
         │ BELONGS_TO                       │ BELONGS_TO
         │                                  │
         ▼                                  ▼
  ┌──────────────────────┐          ┌──────────────────────┐
  │    User (사용자)      │          │   PersonalData       │
  │  UserId: "user_789"  │          │   (개인 정보)         │
  └──────┬───────────────┘          └──────────────────────┘
         │
         │ HAS_ACCESS_TO
         │
         ▼
  ┌──────────────────────┐
  │   Document (문서)     │
  │  DocId: "doc_001"    │
  └──────┬───────────────┘
         │
         │ HAS_CHUNK
         │
         ▼
  ┌──────────────────────┐
  │   VectorChunk        │
  │   (벡터 청크)         │
  └──────────────────────┘
```

## 엔티티 타입 (Entity Types)

### 1. Tenant (고객사)
```json
{
  "entityType": "TENANT",
  "entityId": "tenant_hospital_001",
  "displayName": "서울대병원",
  "properties": {
    "industry": "healthcare",
    "country": "KR",
    "subscriptionTier": "enterprise"
  }
}
```
몌
### 2. Department (부서)
```json
{
  "entityType": "DEPARTMENT",
  "entityId": "dept_cardiology",
  "displayName": "심장내과",
  "properties": {
    "code": "CARD",
    "floor": 3,
    "headOfDepartment": "user_doctor_kim"
  }
}
```

### 3. User (사용자)
```json
{
  "entityType": "USER",
  "entityId": "user_doctor_kim",
  "displayName": "김철수 의사",
  "properties": {
    "role": "doctor",
    "department": "dept_cardiology",
    "email": "kim@hospital.com",
    "level": "senior"
  }
}
```

### 4. Document (문서)
```json
{
  "entityType": "DOCUMENT",
  "entityId": "doc_policy_001",
  "displayName": "진료 규정 매뉴얼 v2.1",
  "properties": {
    "type": "policy",
    "format": "pdf",
    "version": "2.1",
    "category": "regulation",
    "publishDate": "2024-01-15",
    "accessLevel": "confidential"
  }
}
```

### 5. VectorChunk (벡터 청크)
```json
{
  "entityType": "VECTOR_CHUNK",
  "entityId": "chunk_doc_001_p3",
  "displayName": "doc_001 - Page 3",
  "properties": {
    "chunkIndex": 3,
    "pageNumber": 3,
    "tokenCount": 512,
    "embedding": "[0.123, 0.456, ...]"
  }
}
```

## 관계 타입 (Relationship Types)

### 1. BELONGS_TO (소속)
- **User → Department**: 사용자가 부서에 소속
- **Department → Tenant**: 부서가 고객사에 소속
- **User → Tenant**: 사용자가 고객사에 소속 (직접)

### 2. HAS_ACCESS_TO (접근 권한)
- **User → Document**: 사용자가 문서에 접근 가능
- **Department → Document**: 부서가 문서에 접근 가능

### 3. HAS_CHUNK (청크 소유)
- **Document → VectorChunk**: 문서가 벡터 청크를 포함

### 4. MANAGES (관리)
- **User → Department**: 사용자가 부서를 관리
- **User → Document**: 사용자가 문서를 관리

### 5. REFERENCES (참조)
- **Document → Document**: 문서가 다른 문서를 참조
- **VectorChunk → User**: 청크가 사용자를 언급

## 검색 시나리오 예시

### 시나리오 1: 특정 사용자의 접근 가능한 모든 문서
```cypher
MATCH (u:User {userId: "user_doctor_kim"})-[:HAS_ACCESS_TO]->(doc:Document)
RETURN doc
```

### 시나리오 2: 특정 부서의 모든 문서
```cypher
MATCH (dept:Department {deptId: "dept_cardiology"})-[:HAS_ACCESS_TO]->(doc:Document)
RETURN doc

UNION

MATCH (dept:Department)-[:BELONGS_TO]->(u:User)-[:HAS_ACCESS_TO]->(doc:Document)
RETURN doc
```

### 시나리오 3: 고객사 전체 문서 중 특정 카테고리
```cypher
MATCH (tenant:Tenant {tenantId: "tenant_001"})-[*1..3]->(doc:Document)
WHERE doc.properties.category = "regulation"
RETURN doc
```

### 시나리오 4: 사용자 중심 컨텍스트 (2-hop 탐색)
```cypher
MATCH path = (u:User {userId: "user_doctor_kim"})-[*1..2]-(related)
RETURN u, path, related
```

## Vector Store 메타데이터 구조

각 벡터 청크는 다음 메타데이터를 포함합니다:

```json
{
  "tenantId": "tenant_hospital_001",
  "documentId": "doc_policy_001",
  "chunkIndex": 3,
  "pageNumber": 3,
  "accessLevel": "confidential",
  "allowedDepartments": ["dept_cardiology", "dept_emergency"],
  "allowedUsers": ["user_doctor_kim", "user_doctor_lee"],
  "category": "regulation",
  "type": "policy",
  "publishDate": "2024-01-15",
  "source": "pdf",
  "language": "ko"
}
```

## 검색 시 필터링 예시

### 1. 사용자 기반 필터링
```json
{
  "query": "심장질환 진료 규정은?",
  "userId": "user_doctor_kim",
  "filter": {
    "tenantId": "tenant_hospital_001",
    "OR": [
      { "allowedUsers": { "contains": "user_doctor_kim" } },
      { "allowedDepartments": { "contains": "dept_cardiology" } }
    ]
  }
}
```

### 2. 부서 기반 필터링
```json
{
  "query": "환자 개인정보 보호 정책",
  "departmentId": "dept_cardiology",
  "filter": {
    "tenantId": "tenant_hospital_001",
    "allowedDepartments": { "contains": "dept_cardiology" }
  }
}
```

### 3. 문서 타입 기반 필터링
```json
{
  "query": "최신 진료 매뉴얼",
  "filter": {
    "tenantId": "tenant_hospital_001",
    "type": "manual",
    "category": "medical_procedure",
    "publishDate": { "gte": "2024-01-01" }
  }
}
```

## 구현 우선순위

### Phase 1: 기본 온톨로지 구조 (1-2일)
- [x] GraphEntity, GraphRelationship 엔티티 (완료)
- [ ] Tenant → Department → User 계층 구축
- [ ] 기본 관계 타입 정의

### Phase 2: 문서 처리 (2-3일)
- [ ] PDF 파서 구현
- [ ] JSON 파서 구현
- [ ] 문서 청킹 (512 토큰 단위)
- [ ] VectorChunk 엔티티 생성

### Phase 3: 메타데이터 기반 검색 (2-3일)
- [ ] Vector Store 메타데이터 필터링 강화
- [ ] 접근 권한 기반 검색
- [ ] 복합 필터 쿼리 지원

### Phase 4: 배치 인제스션 (1-2일)
- [ ] 대량 문서 업로드 API
- [ ] 비동기 처리 (Background Job)
- [ ] 진행 상황 추적

## 데이터 모델 예시 (Hospital 도메인)

```
tenant_hospital_001 (서울대병원)
  ├─> dept_cardiology (심장내과)
  │     ├─> user_doctor_kim (김철수 의사)
  │     │     ├─> HAS_ACCESS_TO: doc_cardio_guideline_2024
  │     │     └─> HAS_ACCESS_TO: doc_patient_records_kim
  │     └─> user_nurse_park (박영희 간호사)
  │           └─> HAS_ACCESS_TO: doc_nursing_protocol
  │
  ├─> dept_emergency (응급실)
  │     └─> user_doctor_choi (최민수 의사)
  │           └─> HAS_ACCESS_TO: doc_emergency_protocol
  │
  └─> Documents
        ├─> doc_cardio_guideline_2024 (PDF)
        │     ├─> chunk_0 (Vector)
        │     ├─> chunk_1 (Vector)
        │     └─> chunk_2 (Vector)
        │
        ├─> doc_patient_records_kim (JSON)
        │     └─> chunk_0 (Vector)
        │
        └─> doc_hospital_policy_2024 (PDF)
              ├─> chunk_0 (Vector)
              └─> chunk_1 (Vector)
```

## 접근 권한 로직

### 사용자가 문서에 접근 가능한 경우:
1. User → Document 직접 관계 (HAS_ACCESS_TO)
2. User → Department → Document 관계 (부서 권한 상속)
3. Document의 accessLevel이 "public"
4. User가 Document의 owner

### 검색 시 자동 필터링:
```csharp
// HybridRagService.cs에서
var filter = new Dictionary<string, object>
{
    ["tenantId"] = tenantId,
    ["$or"] = new[]
    {
        new { allowedUsers = new { contains = userId } },
        new { allowedDepartments = new { contains = userDepartment } },
        new { accessLevel = "public" }
    }
};
```
