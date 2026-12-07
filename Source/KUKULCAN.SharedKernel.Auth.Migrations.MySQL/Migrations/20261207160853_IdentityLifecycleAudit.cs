using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KUKULCAN.SharedKernel.Auth.Migrations.MySQL.Migrations
{
    /// <inheritdoc />
    public partial class IdentityLifecycleAudit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "IdentityAuditEvents",
                columns: table => new
                {
                    EventId = table.Column<Guid>(type: "char(36)", nullable: false),
                    UserId = table.Column<Guid>(type: "char(36)", nullable: true),
                    ActorId = table.Column<Guid>(type: "char(36)", nullable: true),
                    Operation = table.Column<string>(type: "varchar(128)", maxLength: 128, nullable: false),
                    OccurredAtUtc = table.Column<DateTimeOffset>(type: "datetime", nullable: false),
                    Result = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false),
                    Reason = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: true),
                    Provider = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true),
                    CorrelationId = table.Column<Guid>(type: "char(36)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IdentityAuditEvents", x => x.EventId);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.InsertData(
                table: "Permissions",
                columns: new[] { "PermissionId", "ModuleId", "Code", "Name", "Description", "IsActive" },
                values: new object[,] {
                    { new Guid("30000000-0000-0000-0000-000000000007"), new Guid("10000000-0000-0000-0000-000000000001"), "AUTH.USERS.MANAGE", "Manage users", null, true },
                    { new Guid("30000000-0000-0000-0000-000000000008"), new Guid("10000000-0000-0000-0000-000000000001"), "AUTH.USERS.RESTORE", "Restore users", null, true }
                });

            migrationBuilder.CreateIndex(
                name: "IX_IdentityAuditEvents_ActorId_OccurredAtUtc",
                table: "IdentityAuditEvents",
                columns: new[] { "ActorId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_IdentityAuditEvents_UserId_OccurredAtUtc",
                table: "IdentityAuditEvents",
                columns: new[] { "UserId", "OccurredAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "PermissionId",
                keyValues: new object[] { new Guid("30000000-0000-0000-0000-000000000007"), new Guid("30000000-0000-0000-0000-000000000008") });

            migrationBuilder.DropTable(
                name: "IdentityAuditEvents");
        }
    }
}
