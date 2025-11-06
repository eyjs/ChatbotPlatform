using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ChatbotPlatform.Migrations
{
    /// <inheritdoc />
    public partial class AddVectorStoreAndOptimizeIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "VectorDataEntries",
                columns: table => new
                {
                    Id = table.Column<string>(type: "nvarchar(36)", maxLength: 36, nullable: false),
                    TenantId = table.Column<int>(type: "int", nullable: false),
                    Category = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    EntityType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    EntityId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Content = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    EmbeddingData = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    MetadataJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AccessLevel = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "public"),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VectorDataEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VectorDataEntries_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_GraphRelationships_TenantId_FromEntityId_RelationshipType",
                table: "GraphRelationships",
                columns: new[] { "TenantId", "FromEntityId", "RelationshipType" });

            migrationBuilder.CreateIndex(
                name: "IX_GraphRelationships_TenantId_ToEntityId_RelationshipType",
                table: "GraphRelationships",
                columns: new[] { "TenantId", "ToEntityId", "RelationshipType" });

            migrationBuilder.CreateIndex(
                name: "IX_GraphEntities_TenantId_EntityType_CreatedAt",
                table: "GraphEntities",
                columns: new[] { "TenantId", "EntityType", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_VectorDataEntries_TenantId",
                table: "VectorDataEntries",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_VectorDataEntries_TenantId_AccessLevel",
                table: "VectorDataEntries",
                columns: new[] { "TenantId", "AccessLevel" });

            migrationBuilder.CreateIndex(
                name: "IX_VectorDataEntries_TenantId_Category",
                table: "VectorDataEntries",
                columns: new[] { "TenantId", "Category" });

            migrationBuilder.CreateIndex(
                name: "IX_VectorDataEntries_TenantId_Category_CreatedAt",
                table: "VectorDataEntries",
                columns: new[] { "TenantId", "Category", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_VectorDataEntries_TenantId_EntityId",
                table: "VectorDataEntries",
                columns: new[] { "TenantId", "EntityId" });

            migrationBuilder.CreateIndex(
                name: "IX_VectorDataEntries_TenantId_EntityType",
                table: "VectorDataEntries",
                columns: new[] { "TenantId", "EntityType" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "VectorDataEntries");

            migrationBuilder.DropIndex(
                name: "IX_GraphRelationships_TenantId_FromEntityId_RelationshipType",
                table: "GraphRelationships");

            migrationBuilder.DropIndex(
                name: "IX_GraphRelationships_TenantId_ToEntityId_RelationshipType",
                table: "GraphRelationships");

            migrationBuilder.DropIndex(
                name: "IX_GraphEntities_TenantId_EntityType_CreatedAt",
                table: "GraphEntities");
        }
    }
}
