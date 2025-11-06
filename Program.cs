using ChatbotPlatform.Data;
using ChatbotPlatform.Middleware;
using ChatbotPlatform.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();

// Swagger 설정
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Chatbot Platform API",
        Version = "v1",
        Description = "멀티테넌트 챗봇 플랫폼 API - SSE 스트리밍 지원",
        Contact = new OpenApiContact
        {
            Name = "Chatbot Platform",
            Email = "support@chatbotplatform.com"
        }
    });

    // API Key 인증 스키마 추가
    c.AddSecurityDefinition("ApiKey", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.ApiKey,
        In = ParameterLocation.Header,
        Name = "X-API-Key",
        Description = "테넌트 API Key를 입력하세요 (예: tenant_convention_test_key_12345)"
    });

    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "ApiKey"
                }
            },
            Array.Empty<string>()
        }
    });
});

// Database
builder.Services.AddDbContext<ChatbotDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        sqlOptions => sqlOptions.EnableRetryOnFailure()
    ));

// HttpClient for LLM Providers
builder.Services.AddHttpClient("Ollama", client =>
{
    var baseUrl = builder.Configuration["LlmSettings:Llama3:BaseUrl"] ?? "http://localhost:11434";
    client.BaseAddress = new Uri(baseUrl);
    client.Timeout = TimeSpan.FromMinutes(5); // LLM 응답 대기 시간
});

// LLM Providers
builder.Services.AddScoped<ChatbotPlatform.Providers.Llama3StreamingProvider>();

// Core Services
builder.Services.AddScoped<LlmProviderManager>();
builder.Services.AddScoped<MockChatService>();
builder.Services.AddScoped<RealChatService>();

// RAG Infrastructure
builder.Services.AddSingleton<ChatbotPlatform.Interfaces.IEmbeddingService, ChatbotPlatform.Services.LocalEmbeddingService>();

// Vector Store - MSSQL 기반 (멀티테넌트 지원)
builder.Services.AddScoped<ChatbotPlatform.Interfaces.IVectorStore, ChatbotPlatform.Storage.MssqlVectorStore>();

builder.Services.AddScoped<ChatbotPlatform.Interfaces.ITemplateRenderingService, ChatbotPlatform.Services.TemplateRenderingService>();

// Knowledge Graph & Hybrid RAG
builder.Services.AddScoped<ChatbotPlatform.Interfaces.IKnowledgeGraphStore, ChatbotPlatform.Storage.KnowledgeGraphStore>();
builder.Services.AddScoped<ChatbotPlatform.Interfaces.IIntentClassifier, ChatbotPlatform.Services.IntentClassifier>();
builder.Services.AddScoped<ChatbotPlatform.Interfaces.IHybridRagService, ChatbotPlatform.Services.HybridRagService>();

// Document Processing & Ontology
builder.Services.AddScoped<ChatbotPlatform.Interfaces.IDocumentParserService, ChatbotPlatform.Services.DocumentParserService>();
builder.Services.AddScoped<ChatbotPlatform.Services.ConventionOntologyService>();

// CORS (개발용)
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

// Logging
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.AddDebug();

var app = builder.Build();

// Configure the HTTP request pipeline
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "Chatbot Platform API v1");
        c.RoutePrefix = "swagger";
    });
}

app.UseCors("AllowAll");

// Custom Middleware
app.UseMiddleware<ApiKeyAuthMiddleware>();

app.UseAuthorization();

app.MapControllers();

// Health Check 엔드포인트
app.MapGet("/health", () => new
{
    status = "healthy",
    timestamp = DateTime.UtcNow,
    version = "1.0.0"
}).WithName("HealthCheck");

// 데이터베이스 마이그레이션 자동 적용 (개발 환경)
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<ChatbotDbContext>();
    try
    {
        dbContext.Database.Migrate();
        app.Logger.LogInformation("Database migration completed successfully");
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "An error occurred while migrating the database");
    }
}

app.Logger.LogInformation("Chatbot Platform API is starting...");
app.Logger.LogInformation("Swagger UI available at: /swagger");

app.Run();
