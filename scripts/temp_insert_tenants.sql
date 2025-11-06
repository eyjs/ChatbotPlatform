USE ChatbotPlatform;

-- Delete existing tenants
DELETE FROM GraphRelationships;
DELETE FROM GraphEntities;
DELETE FROM IngestionJobs;
DELETE FROM TenantDataSchemas;
DELETE FROM Tenants;

-- Insert Tenant 1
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
    N'OOO 주식회사',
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

-- Insert Tenant 2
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
    N'ABC 병원',
    'abc_hospital',
    'tenant_abc_hospital_key_xyz789',
    GETDATE(),
    1,
    '{"defaultLanguage":"ko","defaultTemperature":0.5,"defaultTopK":3}',
    '{"domain":"hospital","contextFields":["departmentId","patientId"]}',
    'llama3',
    100,
    500000
);

-- Insert Tenant 3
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
    N'XYZ 쇼핑몰',
    'xyz_shopping',
    'tenant_xyz_shopping_key_def456',
    GETDATE(),
    1,
    '{"defaultLanguage":"ko","defaultTemperature":0.8,"defaultTopK":5}',
    '{"domain":"shopping","contextFields":["customerId","orderId"]}',
    'llama3',
    200,
    2000000
);

-- Verify
SELECT Id, Name, Domain, ApiKey, IsActive FROM Tenants ORDER BY Id;
