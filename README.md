# ChatbotPlatform - 멀티테넌트 챗봇 플랫폼

## 개요

여러 클라이언트 프로젝트에 챗봇 기능을 제공하는 독립형 백엔드 서비스입니다.
SSE(Server-Sent Events) 스트리밍 방식으로 실시간 응답을 제공합니다.

**✨ 실제 LLM 연동 완료!** Mock 모드와 Real 모드(Ollama Llama3) 모두 지원합니다.

## 기술 스택

- .NET 8.0
- ASP.NET Core Web API
- Entity Framework Core
- SQL Server LocalDB
- Swagger/OpenAPI

## 프로젝트 구조

```
ChatbotPlatform/
├── Controllers/
│   └── ChatController.cs         # SSE 스트리밍 API 엔드포인트
├── Services/
│   └── MockChatService.cs        # Mock 챗봇 서비스 (프로토타입용)
├── Middleware/
│   └── ApiKeyAuthMiddleware.cs   # API Key 인증
├── Entities/
│   └── Tenant.cs                 # 테넌트 엔티티
├── Models/
│   ├── ChatRequest.cs            # 요청 모델
│   └── StreamEvent.cs            # SSE 이벤트 모델
├── Data/
│   └── ChatbotDbContext.cs       # EF Core DbContext
└── Migrations/                   # EF Core 마이그레이션
```

## 시작하기

### 1. 데이터베이스 마이그레이션 (자동)

프로젝트 실행 시 자동으로 마이그레이션이 적용됩니다.
수동으로 적용하려면:

```bash
dotnet ef database update
```

### 2. 서버 실행

```bash
cd ChatbotPlatform
dotnet run
```

서버는 `http://localhost:5100`에서 실행됩니다.

### 3. Swagger UI 접속

브라우저에서 다음 주소로 접속:

```
http://localhost:5100/swagger
```

## API 사용 방법

### 인증

모든 API 요청에는 `X-API-Key` 헤더가 필요합니다.

**테스트용 API Key:**
```
tenant_convention_test_key_12345
```

Swagger UI에서 우측 상단 "Authorize" 버튼을 클릭하고 위 API Key를 입력하세요.

### 엔드포인트

#### 1. `/v1/chat/stream` (SSE 스트리밍)

실시간 스트리밍 응답을 제공합니다.

**요청 예시:**

```bash
curl -X POST http://localhost:5100/v1/chat/stream \
  -H "Content-Type: application/json" \
  -H "X-API-Key: tenant_convention_test_key_12345" \
  -d '{
    "question": "오늘 일정이 뭐야?",
    "metadata": {
      "domain": "convention",
      "contextId": 42,
      "user": {
        "id": "user_123",
        "role": "guest"
      }
    }
  }'
```

**응답 형식 (SSE):**

```
data: {"type":"start","content":{"requestId":"abc123","timestamp":"2024-11-01T10:00:00Z"}}

data: {"type":"token","content":"컨"}

data: {"type":"token","content":"벤"}

data: {"type":"token","content":"션"}

data: {"type":"done","content":{"requestId":"abc123","timestamp":"2024-11-01T10:00:05Z","metadata":{"tokens":45,"durationMs":1250,"llmProvider":"mock"}}}

data: [DONE]
```

#### 2. `/v1/chat/ask` (일반 POST)

스트리밍 없이 전체 응답을 한 번에 반환합니다. (테스트용)

**요청 예시:**

```bash
curl -X POST http://localhost:5100/v1/chat/ask \
  -H "Content-Type: application/json" \
  -H "X-API-Key: tenant_convention_test_key_12345" \
  -d '{
    "question": "행사 장소가 어디야?",
    "metadata": {
      "domain": "convention"
    }
  }'
```

**응답:**

```json
{
  "answer": "행사 장소는 서울 코엑스 3층 컨벤션홀입니다.",
  "tenant": "Convention System",
  "domain": "convention",
  "timestamp": "2024-11-01T10:00:00Z"
}
```

#### 3. `/health` (Health Check)

```bash
curl http://localhost:5100/health
```

**응답:**

```json
{
  "status": "healthy",
  "timestamp": "2024-11-01T10:00:00Z",
  "version": "1.0.0"
}
```

## Swagger에서 SSE 스트리밍 테스트

⚠️ **중요**: Swagger UI는 SSE 스트리밍을 실시간으로 표시하지 않습니다.
전체 응답이 완료된 후 한꺼번에 표시됩니다.

### Swagger에서 테스트하는 방법:

1. **Authorize 클릭**
   - API Key 입력: `tenant_convention_test_key_12345`
   - "Authorize" 클릭

2. **POST /v1/chat/ask 엔드포인트 사용 (권장)**
   - "Try it out" 클릭
   - Request body 입력:
     ```json
     {
       "question": "오늘 일정이 뭐야?",
       "metadata": {
         "domain": "convention",
         "user": {
           "id": "test_user",
           "role": "guest"
         }
       }
     }
     ```
   - "Execute" 클릭
   - Response body에서 전체 답변 확인

3. **POST /v1/chat/stream 엔드포인트**
   - 동일하게 테스트 가능하지만, 응답이 SSE 형식으로 표시됩니다
   - 실시간 스트리밍 효과는 브라우저 콘솔이나 curl에서 확인 가능

## 브라우저에서 SSE 실시간 테스트

Swagger 대신 브라우저 개발자 도구를 사용하여 실시간 스트리밍을 확인할 수 있습니다:

```html
<!DOCTYPE html>
<html>
<head>
    <title>SSE Test</title>
</head>
<body>
    <h1>Chatbot SSE Test</h1>
    <button onclick="startStream()">질문하기</button>
    <div id="answer"></div>

    <script>
        function startStream() {
            const answerDiv = document.getElementById('answer');
            answerDiv.innerText = '';

            fetch('http://localhost:5100/v1/chat/stream', {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json',
                    'X-API-Key': 'tenant_convention_test_key_12345'
                },
                body: JSON.stringify({
                    question: '오늘 일정이 뭐야?',
                    metadata: {
                        domain: 'convention'
                    }
                })
            })
            .then(response => {
                const reader = response.body.getReader();
                const decoder = new TextDecoder();

                function read() {
                    reader.read().then(({ done, value }) => {
                        if (done) return;

                        const text = decoder.decode(value);
                        const lines = text.split('\n\n');

                        lines.forEach(line => {
                            if (!line.startsWith('data: ')) return;
                            const data = line.slice(6);
                            if (data === '[DONE]') return;

                            try {
                                const event = JSON.parse(data);
                                if (event.type === 'token') {
                                    answerDiv.innerText += event.content;
                                }
                            } catch (e) {}
                        });

                        read();
                    });
                }

                read();
            });
        }
    </script>
</body>
</html>
```

## 모드 선택

### Mock 모드 (기본)
```json
// appsettings.json
"ChatbotMode": "Mock"
```
- Ollama 불필요, 즉시 테스트 가능
- 고정된 Mock 응답 반환

| 질문 키워드 | 응답 |
|------------|------|
| "일정" | 컨벤션 일정 정보 |
| "장소", "위치" | 행사 장소 정보 |
| "정보", "내 정보" | 사용자 정보 |

### Real 모드 (실제 AI)
```json
// appsettings.json
"ChatbotMode": "Real"
```
- Ollama Llama3 실제 AI 응답
- SSE 스트리밍 지원
- 도메인별 자동 프롬프트 적용

**Ollama 설치 필요:**
```bash
# Ollama 설치
winget install Ollama.Ollama

# Llama3 모델 다운로드
ollama pull llama3

# 서버 실행
ollama serve
```

## 완료된 기능

- [x] ✅ SSE 스트리밍 API
- [x] ✅ API Key 인증
- [x] ✅ 멀티테넌트 데이터베이스
- [x] ✅ Mock 챗봇 서비스
- [x] ✅ **실제 LLM Provider 연동 (Ollama Llama3)**
- [x] ✅ **Mock/Real 모드 전환**
- [x] ✅ **도메인별 시스템 프롬프트**

## 다음 단계

- [ ] RAG 시스템 통합 (Vector Store + Embedding)
- [ ] Gemini, OpenAI Provider 추가
- [ ] 메타데이터 기반 동적 라우팅
- [ ] Rate Limiting 구현
- [ ] 다중 테넌트 Vector Store
- [ ] Admin API (테넌트 관리)

## 문제 해결

### 데이터베이스 연결 오류

LocalDB가 설치되어 있는지 확인하세요:

```bash
sqllocaldb info
```

LocalDB가 없으면 SQL Server Express를 설치하거나, `appsettings.json`의 연결 문자열을 수정하세요.

### 포트 충돌

`appsettings.json`에서 포트 변경:

```json
{
  "Kestrel": {
    "Endpoints": {
      "Http": {
        "Url": "http://localhost:5100"  // 다른 포트로 변경
      }
    }
  }
}
```

## 라이선스

MIT
