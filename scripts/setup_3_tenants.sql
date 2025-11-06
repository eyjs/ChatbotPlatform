-- ============================================
-- ChatbotPlatform: 3개 테넌트 설정 스크립트
-- ============================================

USE ChatbotPlatform;
GO

-- 기존 Tenant 데이터 삭제 (테스트용)
DELETE FROM GraphRelationships;
DELETE FROM GraphEntities;
DELETE FROM IngestionJobs;
DELETE FROM TenantDataSchemas;
DELETE FROM Tenants;
GO

-- ============================================
-- Tenant 1: OOO 주식회사 (행사 관리)
-- ============================================
INSERT INTO Tenants (
    Name,
    Domain,
    ApiKey,
    CreatedAt,
    IsActive,
    SettingsJson,
    MetadataSchemaJson,
    LlmProvider,
    RequestsPerMinute,
    MaxTokensPerDay
)
VALUES (
    'OOO 주식회사',
    'ooo_convention',
    'tenant_ooo_convention_key_abc123',
    GETDATE(),
    1,
    '{"defaultLanguage":"ko","defaultTemperature":0.7,"defaultTopK":5,"customPrompts":{"convention":"당신은 행사 안내 전문 AI 어시스턴트입니다. 친절하고 정확하게 답변해주세요."}}',
    '{"domain":"convention","contextFields":["conventionId","guestId"],"availableIntents":["personal_info","personal_schedule","event_info","notice","general"]}',
    'llama3',
    120,
    1000000
);
PRINT '✅ Tenant 1: OOO 주식회사 생성 완료';

-- ============================================
-- Tenant 2: ABC 병원 (의료 기관)
-- ============================================
INSERT INTO Tenants (
    Name,
    Domain,
    ApiKey,
    CreatedAt,
    IsActive,
    SettingsJson,
    MetadataSchemaJson,
    LlmProvider,
    RequestsPerMinute,
    MaxTokensPerDay
)
VALUES (
    'ABC 병원',
    'abc_hospital',
    'tenant_abc_hospital_key_xyz789',
    GETDATE(),
    1,
    '{"defaultLanguage":"ko","defaultTemperature":0.5,"defaultTopK":3,"customPrompts":{"hospital":"당신은 의료 상담 AI 어시스턴트입니다. 정확하고 전문적으로 답변하되, 의료 자문은 하지 마세요."}}',
    '{"domain":"hospital","contextFields":["departmentId","patientId","doctorId"],"availableIntents":["patient_info","appointment","medical_record","department_info","general"]}',
    'llama3',
    100,
    500000
);
PRINT '✅ Tenant 2: ABC 병원 생성 완료';

-- ============================================
-- Tenant 3: XYZ 쇼핑몰 (이커머스)
-- ============================================
INSERT INTO Tenants (
    Name,
    Domain,
    ApiKey,
    CreatedAt,
    IsActive,
    SettingsJson,
    MetadataSchemaJson,
    LlmProvider,
    RequestsPerMinute,
    MaxTokensPerDay
)
VALUES (
    'XYZ 쇼핑몰',
    'xyz_shopping',
    'tenant_xyz_shopping_key_def456',
    GETDATE(),
    1,
    '{"defaultLanguage":"ko","defaultTemperature":0.8,"defaultTopK":5,"customPrompts":{"shopping":"당신은 고객 지원 AI 어시스턴트입니다. 친절하고 유쾌하게 답변해주세요."}}',
    '{"domain":"shopping","contextFields":["customerId","orderId","productId"],"availableIntents":["order_inquiry","product_recommendation","customer_info","policy","general"]}',
    'llama3',
    200,
    2000000
);
PRINT '✅ Tenant 3: XYZ 쇼핑몰 생성 완료';

GO

-- ============================================
-- 결과 확인
-- ============================================
PRINT '';
PRINT '========================================';
PRINT '생성된 Tenant 목록:';
PRINT '========================================';

SELECT
    Id,
    Name,
    Domain,
    ApiKey,
    LlmProvider,
    RequestsPerMinute as 'Req/Min',
    MaxTokensPerDay as 'Max Tokens/Day',
    IsActive,
    CreatedAt
FROM Tenants
ORDER BY Id;

PRINT '';
PRINT '========================================';
PRINT '✅ 3개 Tenant 설정 완료!';
PRINT '';
PRINT 'API Keys:';
PRINT '1. OOO 주식회사: tenant_ooo_convention_key_abc123';
PRINT '2. ABC 병원: tenant_abc_hospital_key_xyz789';
PRINT '3. XYZ 쇼핑몰: tenant_xyz_shopping_key_def456';
PRINT '========================================';
GO
