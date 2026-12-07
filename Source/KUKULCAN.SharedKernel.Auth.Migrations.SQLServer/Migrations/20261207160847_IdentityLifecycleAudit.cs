using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KUKULCAN.SharedKernel.Auth.Migrations.SQLServer.Migrations
{
    /// <inheritdoc />
    public partial class IdentityLifecycleAudit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "IdentityAuditEvents",
                schema: "Auth",
                columns: table => new
                {
                    EventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ActorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Operation = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    OccurredAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Result = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Provider = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CorrelationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IdentityAuditEvents", x => x.EventId);
                });

            migrationBuilder.InsertData(
                table: "Permissions", schema: "Auth",
                columns: new[] { "PermissionId", "ModuleId", "Code", "Name", "Description", "IsActive" },
                values: new object[,] {
                    { new Guid("30000000-0000-0000-0000-000000000007"), new Guid("10000000-0000-0000-0000-000000000001"), "AUTH.USERS.MANAGE", "Manage users", null, true },
                    { new Guid("30000000-0000-0000-0000-000000000008"), new Guid("10000000-0000-0000-0000-000000000001"), "AUTH.USERS.RESTORE", "Restore users", null, true }
                });

            migrationBuilder.CreateIndex(
                name: "IX_IdentityAuditEvents_ActorId_OccurredAtUtc",
                schema: "Auth",
                table: "IdentityAuditEvents",
                columns: new[] { "ActorId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_IdentityAuditEvents_UserId_OccurredAtUtc",
                schema: "Auth",
                table: "IdentityAuditEvents",
                columns: new[] { "UserId", "OccurredAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "Permissions", schema: "Auth",
                keyColumn: "PermissionId",
                keyValues: new object[] { new Guid("30000000-0000-0000-0000-000000000007"), new Guid("30000000-0000-0000-0000-000000000008") });

            migrationBuilder.DropTable(
                name: "IdentityAuditEvents",
                schema: "Auth");
        }
    }
}
