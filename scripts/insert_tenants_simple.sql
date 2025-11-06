-- Clean existing data
DELETE FROM GraphRelationships WHERE TenantId IN (SELECT Id FROM Tenants);
DELETE FROM GraphEntities WHERE TenantId IN (SELECT Id FROM Tenants);
DELETE FROM IngestionJobs WHERE TenantId IN (SELECT Id FROM Tenants);
DELETE FROM TenantDataSchemas WHERE TenantId IN (SELECT Id FROM Tenants);
DELETE FROM Tenants;

-- Tenant 1: OOO 주식회사
INSERT INTO Tenants (Name, Domain, ApiKey, IsActive, LlmProvider, RequestsPerMinute, MaxTokensPerDay, SettingsJson, MetadataSchemaJson)
VALUES (N'OOO 주식회사', 'ooo_convention', 'tenant_ooo_convention_key_abc123', 1, 'llama3', 120, 1000000, '{}', '{}');

-- Tenant 2: ABC 병원
INSERT INTO Tenants (Name, Domain, ApiKey, IsActive, LlmProvider, RequestsPerMinute, MaxTokensPerDay, SettingsJson, MetadataSchemaJson)
VALUES (N'ABC 병원', 'abc_hospital', 'tenant_abc_hospital_key_xyz789', 1, 'llama3', 100, 500000, '{}', '{}');

-- Tenant 3: XYZ 쇼핑몰
INSERT INTO Tenants (Name, Domain, ApiKey, IsActive, LlmProvider, RequestsPerMinute, MaxTokensPerDay, SettingsJson, MetadataSchemaJson)
VALUES (N'XYZ 쇼핑몰', 'xyz_shopping', 'tenant_xyz_shopping_key_def456', 1, 'llama3', 200, 2000000, '{}', '{}');

SELECT Id, Name, Domain, ApiKey, IsActive FROM Tenants;
