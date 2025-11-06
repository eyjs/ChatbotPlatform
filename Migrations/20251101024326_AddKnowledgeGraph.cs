using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ChatbotPlatform.Migrations
{
    /// <inheritdoc />
    public partial class AddKnowledgeGraph : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "GraphEntities",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<int>(type: "int", nullable: false),
                    EntityType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    EntityId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    PropertiesJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SearchableText = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    MetadataJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GraphEntities", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GraphEntities_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "GraphRelationships",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<int>(type: "int", nullable: false),
                    FromEntityId = table.Column<int>(type: "int", nullable: false),
                    ToEntityId = table.Column<int>(type: "int", nullable: false),
                    RelationshipType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    PropertiesJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Weight = table.Column<double>(type: "float", nullable: false, defaultValue: 1.0),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GraphRelationships", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GraphRelationships_GraphEntities_FromEntityId",
                        column: x => x.FromEntityId,
                        principalTable: "GraphEntities",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_GraphRelationships_GraphEntities_ToEntityId",
                        column: x => x.ToEntityId,
                        principalTable: "GraphEntities",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_GraphRelationships_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_GraphEntities_TenantId",
                table: "GraphEntities",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_GraphEntities_TenantId_EntityId",
                table: "GraphEntities",
                columns: new[] { "TenantId", "EntityId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GraphEntities_TenantId_EntityType",
                table: "GraphEntities",
                columns: new[] { "TenantId", "EntityType" });

            migrationBuilder.CreateIndex(
                name: "IX_GraphRelationships_FromEntityId",
                table: "GraphRelationships",
                column: "FromEntityId");

            migrationBuilder.CreateIndex(
                name: "IX_GraphRelationships_TenantId",
                table: "GraphRelationships",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_GraphRelationships_TenantId_RelationshipType",
                table: "GraphRelationships",
                columns: new[] { "TenantId", "RelationshipType" });

            migrationBuilder.CreateIndex(
                name: "IX_GraphRelationships_ToEntityId",
                table: "GraphRelationships",
                column: "ToEntityId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GraphRelationships");

            migrationBuilder.DropTable(
                name: "GraphEntities");
        }
    }
}
