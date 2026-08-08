using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bridge.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BridgeMappings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    TenantId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ZaloConversationId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ViberConversationId = table.Column<Guid>(type: "TEXT", nullable: false),
                    SyncZaloToViber = table.Column<bool>(type: "INTEGER", nullable: false),
                    SyncViberToZalo = table.Column<bool>(type: "INTEGER", nullable: false),
                    Enabled = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BridgeMappings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "BridgeMessages",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    TenantId = table.Column<Guid>(type: "TEXT", nullable: false),
                    MappingId = table.Column<Guid>(type: "TEXT", nullable: false),
                    SourcePlatform = table.Column<int>(type: "INTEGER", nullable: false),
                    SourceConversationId = table.Column<Guid>(type: "TEXT", nullable: false),
                    SourceMessageId = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                    SenderId = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                    SenderName = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                    MessageType = table.Column<int>(type: "INTEGER", nullable: false),
                    Text = table.Column<string>(type: "TEXT", nullable: false),
                    Timestamp = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    DestinationPlatform = table.Column<int>(type: "INTEGER", nullable: false),
                    DestinationConversationId = table.Column<Guid>(type: "TEXT", nullable: false),
                    DestinationMessageId = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    RetryCount = table.Column<int>(type: "INTEGER", nullable: false),
                    Error = table.Column<string>(type: "TEXT", maxLength: 2048, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BridgeMessages", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Conversations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    TenantId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Platform = table.Column<int>(type: "INTEGER", nullable: false),
                    ExternalConversationId = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                    DisplayName = table.Column<string>(type: "TEXT", maxLength: 512, nullable: false),
                    Fingerprint = table.Column<string>(type: "TEXT", maxLength: 128, nullable: true),
                    ClaimStatus = table.Column<int>(type: "INTEGER", nullable: false),
                    ClaimedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    ClaimedBySetupSessionId = table.Column<Guid>(type: "TEXT", nullable: true),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                    LastSeenAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Conversations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Tenants",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Code = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Tenants", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BridgeMappings_TenantId",
                table: "BridgeMappings",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_BridgeMappings_ZaloConversationId_ViberConversationId",
                table: "BridgeMappings",
                columns: new[] { "ZaloConversationId", "ViberConversationId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BridgeMessages_CreatedAt",
                table: "BridgeMessages",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_BridgeMessages_SourcePlatform_SourceMessageId",
                table: "BridgeMessages",
                columns: new[] { "SourcePlatform", "SourceMessageId" });

            migrationBuilder.CreateIndex(
                name: "IX_BridgeMessages_TenantId_Status",
                table: "BridgeMessages",
                columns: new[] { "TenantId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Conversations_Platform_ExternalConversationId",
                table: "Conversations",
                columns: new[] { "Platform", "ExternalConversationId" });

            migrationBuilder.CreateIndex(
                name: "IX_Conversations_TenantId_Platform",
                table: "Conversations",
                columns: new[] { "TenantId", "Platform" });

            migrationBuilder.CreateIndex(
                name: "IX_Tenants_Code",
                table: "Tenants",
                column: "Code",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BridgeMappings");

            migrationBuilder.DropTable(
                name: "BridgeMessages");

            migrationBuilder.DropTable(
                name: "Conversations");

            migrationBuilder.DropTable(
                name: "Tenants");
        }
    }
}
