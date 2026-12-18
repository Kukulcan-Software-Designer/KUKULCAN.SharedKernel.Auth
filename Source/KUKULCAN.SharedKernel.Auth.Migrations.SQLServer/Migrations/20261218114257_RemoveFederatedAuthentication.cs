using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KUKULCAN.SharedKernel.Auth.Migrations.SQLServer.Migrations
{
    /// <inheritdoc />
    public partial class RemoveFederatedAuthentication : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FederatedIdentityLinks",
                schema: "Auth");

            migrationBuilder.DropTable(
                name: "FederatedIdentities",
                schema: "Auth");

            migrationBuilder.DropColumn(
                name: "Provider",
                schema: "Auth",
                table: "IdentityAuditEvents");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Provider",
                schema: "Auth",
                table: "IdentityAuditEvents",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "FederatedIdentities",
                schema: "Auth",
                columns: table => new
                {
                    Provider = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Subject = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FederatedIdentities", x => new { x.Provider, x.Subject });
                    table.ForeignKey(
                        name: "FK_FederatedIdentities_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "Auth",
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FederatedIdentityLinks",
                schema: "Auth",
                columns: table => new
                {
                    LinkId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Provider = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Subject = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    LinkedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UnlinkedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FederatedIdentityLinks", x => x.LinkId);
                    table.ForeignKey(
                        name: "FK_FederatedIdentityLinks_FederatedIdentities_Provider_Subject",
                        columns: x => new { x.Provider, x.Subject },
                        principalSchema: "Auth",
                        principalTable: "FederatedIdentities",
                        principalColumns: new[] { "Provider", "Subject" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FederatedIdentities_UserId",
                schema: "Auth",
                table: "FederatedIdentities",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_AuthFederatedIdentityLinks_History",
                schema: "Auth",
                table: "FederatedIdentityLinks",
                columns: new[] { "Provider", "Subject", "LinkedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_AuthFederatedIdentityLinks_Active",
                schema: "Auth",
                table: "FederatedIdentityLinks",
                columns: new[] { "Provider", "Subject" },
                unique: true,
                filter: "[UnlinkedAtUtc] IS NULL");

            migrationBuilder.Sql("""
                CREATE TRIGGER [Auth].[TR_FederatedIdentities_ProtectOwner]
                ON [Auth].[FederatedIdentities] AFTER UPDATE, DELETE AS
                BEGIN
                    SET NOCOUNT ON;
                    IF EXISTS (SELECT 1 FROM inserted) OR EXISTS (SELECT 1 FROM deleted)
                        THROW 51000, 'Federated identity ownership is permanent and cannot be modified or deleted', 1;
                END;
                """);

            migrationBuilder.Sql("""
                CREATE TRIGGER [Auth].[TR_FederatedIdentityLinks_ProtectHistory]
                ON [Auth].[FederatedIdentityLinks] AFTER UPDATE, DELETE AS
                BEGIN
                    SET NOCOUNT ON;
                    IF EXISTS (SELECT 1 FROM deleted d LEFT JOIN inserted i ON i.LinkId = d.LinkId WHERE i.LinkId IS NULL)
                        THROW 51001, 'Federated identity link history cannot be deleted', 1;
                    IF EXISTS (
                        SELECT 1 FROM deleted d INNER JOIN inserted i ON i.LinkId = d.LinkId
                        WHERE d.UnlinkedAtUtc IS NOT NULL OR i.UnlinkedAtUtc IS NULL
                           OR d.Provider <> i.Provider OR d.Subject <> i.Subject OR d.LinkedAtUtc <> i.LinkedAtUtc
                    )
                        THROW 51002, 'Federated identity link history is immutable except for one-way unlink', 1;
                END;
                """);
        }
    }
}
