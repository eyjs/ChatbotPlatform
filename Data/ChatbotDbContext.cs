using ChatbotPlatform.Entities;
using Microsoft.EntityFrameworkCore;

namespace ChatbotPlatform.Data;

public class ChatbotDbContext : DbContext
{
    public ChatbotDbContext(DbContextOptions<ChatbotDbContext> options)
        : base(options)
    {
    }

    public DbSet<Tenant> Tenants { get; set; }
    public DbSet<TenantDataSchema> TenantDataSchemas { get; set; }
    public DbSet<IngestionJob> IngestionJobs { get; set; }
    public DbSet<GraphEntity> GraphEntities { get; set; }
    public DbSet<GraphRelationship> GraphRelationships { get; set; }
    public DbSet<VectorDataEntry> VectorDataEntries { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Tenant>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.ApiKey).IsUnique();
            entity.HasIndex(e => e.Domain);

            entity.Property(e => e.Name).HasMaxLength(200).IsRequired();
            entity.Property(e => e.Domain).HasMaxLength(50).IsRequired();
            entity.Property(e => e.ApiKey).HasMaxLength(100).IsRequired();
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.LlmProvider).HasMaxLength(50).HasDefaultValue("llama3");
        });

        // Seed 데이터 - 테스트용 테넌트
        modelBuilder.Entity<Tenant>().HasData(
            new Tenant
            {
                Id = 1,
                Name = "Convention System",
                Domain = "convention",
                ApiKey = "tenant_convention_test_key_12345",
                CreatedAt = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                IsActive = true,
                LlmProvider = "llama3",
                RequestsPerMinute = 60,
                MaxTokensPerDay = 100000,
                SettingsJson = "{\"defaultLanguage\":\"ko\",\"defaultTemperature\":0.7}",
                MetadataSchemaJson = "{\"domain\":\"convention\"}"
            }
        );

        // TenantDataSchema 설정
        modelBuilder.Entity<TenantDataSchema>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.TenantId, e.DataType }).IsUnique();

            entity.Property(e => e.DataType).HasMaxLength(50).IsRequired();
            entity.Property(e => e.DisplayName).HasMaxLength(100);
            entity.Property(e => e.Template).HasMaxLength(500);
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("GETUTCDATE()");

            entity.HasOne(e => e.Tenant)
                  .WithMany()
                  .HasForeignKey(e => e.TenantId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // IngestionJob 설정
        modelBuilder.Entity<IngestionJob>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.TenantId);
            entity.HasIndex(e => new { e.TenantId, e.StartedAt });

            entity.Property(e => e.JobType).HasMaxLength(20).IsRequired();
            entity.Property(e => e.DataType).HasMaxLength(50);
            entity.Property(e => e.Status).HasMaxLength(20).IsRequired();
            entity.Property(e => e.StartedAt).HasDefaultValueSql("GETUTCDATE()");

            entity.HasOne(e => e.Tenant)
                  .WithMany()
                  .HasForeignKey(e => e.TenantId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // GraphEntity 설정
        modelBuilder.Entity<GraphEntity>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.TenantId);
            entity.HasIndex(e => new { e.TenantId, e.EntityType }); // 타입별 조회 최적화
            entity.HasIndex(e => new { e.TenantId, e.EntityId }).IsUnique(); // 중복 방지 + 검색 최적화
            entity.HasIndex(e => new { e.TenantId, e.EntityType, e.CreatedAt }); // 최근 엔티티 조회 최적화

            entity.Property(e => e.EntityType).HasMaxLength(50).IsRequired();
            entity.Property(e => e.EntityId).HasMaxLength(200).IsRequired();
            entity.Property(e => e.DisplayName).HasMaxLength(200).IsRequired();
            entity.Property(e => e.PropertiesJson).IsRequired();
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("GETUTCDATE()");

            entity.HasOne(e => e.Tenant)
                  .WithMany()
                  .HasForeignKey(e => e.TenantId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // GraphRelationship 설정
        modelBuilder.Entity<GraphRelationship>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.TenantId);
            entity.HasIndex(e => e.FromEntityId);
            entity.HasIndex(e => e.ToEntityId);
            entity.HasIndex(e => new { e.TenantId, e.RelationshipType }); // 관계 타입별 조회 최적화
            entity.HasIndex(e => new { e.TenantId, e.FromEntityId, e.RelationshipType }); // BFS 탐색 최적화
            entity.HasIndex(e => new { e.TenantId, e.ToEntityId, e.RelationshipType }); // 역방향 탐색 최적화

            entity.Property(e => e.RelationshipType).HasMaxLength(50).IsRequired();
            entity.Property(e => e.Weight).HasDefaultValue(1.0);
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("GETUTCDATE()");

            entity.HasOne(e => e.Tenant)
                  .WithMany()
                  .HasForeignKey(e => e.TenantId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.FromEntity)
                  .WithMany(e => e.OutgoingRelationships)
                  .HasForeignKey(e => e.FromEntityId)
                  .OnDelete(DeleteBehavior.NoAction);

            entity.HasOne(e => e.ToEntity)
                  .WithMany(e => e.IncomingRelationships)
                  .HasForeignKey(e => e.ToEntityId)
                  .OnDelete(DeleteBehavior.NoAction);
        });

        // VectorDataEntry 설정
        modelBuilder.Entity<VectorDataEntry>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.TenantId); // 테넌트별 필터링
            entity.HasIndex(e => new { e.TenantId, e.Category }); // 카테고리별 조회 최적화
            entity.HasIndex(e => new { e.TenantId, e.EntityType }); // 엔티티 타입별 조회 최적화
            entity.HasIndex(e => new { e.TenantId, e.EntityId }); // 특정 엔티티 벡터 조회 최적화
            entity.HasIndex(e => new { e.TenantId, e.AccessLevel }); // 접근 레벨별 조회 최적화
            entity.HasIndex(e => new { e.TenantId, e.Category, e.CreatedAt }); // 최근 문서 조회 최적화

            entity.Property(e => e.Id).HasMaxLength(36).IsRequired();
            entity.Property(e => e.Category).HasMaxLength(50).IsRequired();
            entity.Property(e => e.EntityType).HasMaxLength(50);
            entity.Property(e => e.EntityId).HasMaxLength(200);
            entity.Property(e => e.Content).IsRequired();
            entity.Property(e => e.EmbeddingData).IsRequired();
            entity.Property(e => e.AccessLevel).HasMaxLength(20).HasDefaultValue("public");
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
            entity.Property(e => e.UpdatedAt).HasDefaultValueSql("GETUTCDATE()");

            entity.HasOne(e => e.Tenant)
                  .WithMany()
                  .HasForeignKey(e => e.TenantId)
                  .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
