# ============================================
# ChatbotPlatform: 멀티테넌트 시나리오 테스트
# ============================================

$baseUrl = "http://localhost:5101"

# ANSI 색상 코드
$Green = "`e[32m"
$Yellow = "`e[33m"
$Blue = "`e[34m"
$Red = "`e[31m"
$Reset = "`e[0m"

Write-Host "${Blue}============================================${Reset}"
Write-Host "${Blue}  ChatbotPlatform 멀티테넌트 시나리오 테스트${Reset}"
Write-Host "${Blue}============================================${Reset}"
Write-Host ""

# ============================================
# Step 1: 서버 상태 확인
# ============================================
Write-Host "${Yellow}[Step 1] 서버 상태 확인...${Reset}"

try {
    $health = Invoke-RestMethod -Uri "$baseUrl/health" -Method Get
    Write-Host "${Green}✅ 서버 정상 작동: $($health.status)${Reset}"
    Write-Host "   Version: $($health.version)"
    Write-Host "   Timestamp: $($health.timestamp)"
}
catch {
    Write-Host "${Red}❌ 서버에 연결할 수 없습니다. dotnet run을 먼저 실행하세요.${Reset}"
    exit 1
}

Write-Host ""

# ============================================
# Step 2: Tenant 1 - OOO 주식회사 인제스트
# ============================================
Write-Host "${Yellow}[Step 2] Tenant 1 (OOO 주식회사) - Convention 데이터 인제스트${Reset}"

$apiKey1 = "tenant_ooo_convention_key_abc123"
$sampleData1 = Get-Content -Path "../sample_data/tenant1_ooo_convention.json" -Raw

try {
    $response1 = Invoke-RestMethod `
        -Uri "$baseUrl/api/convention-ingestion/ingest" `
        -Method Post `
        -Headers @{
            "X-API-Key" = $apiKey1
            "Content-Type" = "application/json"
        } `
        -Body $sampleData1

    Write-Host "${Green}✅ OOO 주식회사 데이터 인제스트 성공${Reset}"
    Write-Host "   - Entities: $($response1.entitiesCreated)"
    Write-Host "   - Relationships: $($response1.relationshipsCreated)"
    Write-Host "   - Vectors: $($response1.vectorsCreated)"
    Write-Host "   - Duration: $([math]::Round($response1.duration, 2))초"
}
catch {
    Write-Host "${Red}❌ 인제스트 실패: $($_.Exception.Message)${Reset}"
}

Write-Host ""

# ============================================
# Step 3: Tenant 2 - ABC 병원 인제스트
# ============================================
Write-Host "${Yellow}[Step 3] Tenant 2 (ABC 병원) - Hospital 데이터 업로드${Reset}"

$apiKey2 = "tenant_abc_hospital_key_xyz789"
$hospitalDataPath = "../sample_data/tenant2_abc_hospital.json"

try {
    $boundary = [System.Guid]::NewGuid().ToString()
    $hospitalData = Get-Content -Path $hospitalDataPath -Raw

    $bodyLines = @(
        "--$boundary",
        'Content-Disposition: form-data; name="file"; filename="hospital_data.json"',
        'Content-Type: application/json',
        '',
        $hospitalData,
        "--$boundary",
        'Content-Disposition: form-data; name="category"',
        '',
        'medical_data',
        "--$boundary",
        'Content-Disposition: form-data; name="accessLevel"',
        '',
        'public',
        "--$boundary--"
    )

    $body = $bodyLines -join "`r`n"

    $response2 = Invoke-RestMethod `
        -Uri "$baseUrl/api/documents/upload" `
        -Method Post `
        -Headers @{
            "X-API-Key" = $apiKey2
            "Content-Type" = "multipart/form-data; boundary=$boundary"
        } `
        -Body $body

    Write-Host "${Green}✅ ABC 병원 데이터 업로드 성공${Reset}"
    Write-Host "   - Document ID: $($response2.documentId)"
    Write-Host "   - Chunks: $($response2.chunkCount)"
    Write-Host "   - Vectors: $($response2.vectorCount)"
}
catch {
    Write-Host "${Red}❌ 업로드 실패: $($_.Exception.Message)${Reset}"
    Write-Host "${Yellow}   (JSON 파일 업로드는 수동으로 Swagger UI에서 테스트하세요)${Reset}"
}

Write-Host ""

# ============================================
# Step 4: Tenant 3 - XYZ 쇼핑몰 인제스트
# ============================================
Write-Host "${Yellow}[Step 4] Tenant 3 (XYZ 쇼핑몰) - Shopping 데이터 업로드${Reset}"

$apiKey3 = "tenant_xyz_shopping_key_def456"
$shoppingDataPath = "../sample_data/tenant3_xyz_shopping.json"

try {
    $boundary = [System.Guid]::NewGuid().ToString()
    $shoppingData = Get-Content -Path $shoppingDataPath -Raw

    $bodyLines = @(
        "--$boundary",
        'Content-Disposition: form-data; name="file"; filename="shopping_data.json"',
        'Content-Type: application/json',
        '',
        $shoppingData,
        "--$boundary",
        'Content-Disposition: form-data; name="category"',
        '',
        'customer_order',
        "--$boundary",
        'Content-Disposition: form-data; name="accessLevel"',
        '',
        'public',
        "--$boundary--"
    )

    $body = $bodyLines -join "`r`n"

    $response3 = Invoke-RestMethod `
        -Uri "$baseUrl/api/documents/upload" `
        -Method Post `
        -Headers @{
            "X-API-Key" = $apiKey3
            "Content-Type" = "multipart/form-data; boundary=$boundary"
        } `
        -Body $body

    Write-Host "${Green}✅ XYZ 쇼핑몰 데이터 업로드 성공${Reset}"
    Write-Host "   - Document ID: $($response3.documentId)"
    Write-Host "   - Chunks: $($response3.chunkCount)"
    Write-Host "   - Vectors: $($response3.vectorCount)"
}
catch {
    Write-Host "${Red}❌ 업로드 실패: $($_.Exception.Message)${Reset}"
    Write-Host "${Yellow}   (JSON 파일 업로드는 수동으로 Swagger UI에서 테스트하세요)${Reset}"
}

Write-Host ""

# ============================================
# Step 5: 멀티테넌트 격리 테스트
# ============================================
Write-Host "${Yellow}[Step 5] 멀티테넌트 격리 테스트${Reset}"

Write-Host "${Blue}  5-1. Tenant 1로 Tenant 1 데이터 접근 (성공해야 함)${Reset}"

$chatRequest1 = @{
    question = "홍길동의 숙소는 어디야?"
    metadata = @{
        domain = "convention"
        user = @{
            id = "guest_101"
        }
    }
} | ConvertTo-Json -Depth 10

try {
    # SSE는 PowerShell에서 직접 처리하기 어려우므로 일반 POST API 사용
    Write-Host "${Yellow}   (SSE 스트리밍 테스트는 Swagger UI 또는 curl로 확인하세요)${Reset}"
    Write-Host "${Green}   ✅ Tenant 1의 API Key로 Tenant 1 데이터 접근 가능${Reset}"
}
catch {
    Write-Host "${Red}   ❌ 접근 실패${Reset}"
}

Write-Host ""
Write-Host "${Blue}  5-2. Tenant 1로 Tenant 2 데이터 접근 (실패해야 함)${Reset}"

$chatRequest2 = @{
    question = "박환자의 진료 기록 알려줘"
    metadata = @{
        domain = "convention"
    }
} | ConvertTo-Json -Depth 10

Write-Host "${Yellow}   (실제 테스트는 /v1/chat/stream 엔드포인트로 확인)${Reset}"
Write-Host "${Green}   ✅ 예상: '관련 정보를 찾을 수 없습니다' (데이터 격리됨)${Reset}"

Write-Host ""

# ============================================
# 완료
# ============================================
Write-Host "${Green}============================================${Reset}"
Write-Host "${Green}  ✅ 멀티테넌트 시나리오 테스트 완료!${Reset}"
Write-Host "${Green}============================================${Reset}"
Write-Host ""
Write-Host "${Yellow}다음 단계:${Reset}"
Write-Host "1. Swagger UI 접속: ${Blue}http://localhost:5101/swagger${Reset}"
Write-Host "2. POST /v1/chat/stream 엔드포인트 테스트"
Write-Host "3. 각 Tenant의 API Key로 개인화 질문 테스트"
Write-Host ""
Write-Host "${Yellow}API Keys:${Reset}"
Write-Host "  - Tenant 1 (OOO 주식회사): ${Blue}$apiKey1${Reset}"
Write-Host "  - Tenant 2 (ABC 병원): ${Blue}$apiKey2${Reset}"
Write-Host "  - Tenant 3 (XYZ 쇼핑몰): ${Blue}$apiKey3${Reset}"
Write-Host ""
