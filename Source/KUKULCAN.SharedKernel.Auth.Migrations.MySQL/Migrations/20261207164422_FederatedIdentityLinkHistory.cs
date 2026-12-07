using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KUKULCAN.SharedKernel.Auth.Migrations.MySQL.Migrations
{
    /// <inheritdoc />
    public partial class FederatedIdentityLinkHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_FederatedIdentities_Users_UserId",
                table: "FederatedIdentities");

            migrationBuilder.CreateTable(
                name: "FederatedIdentityLinks",
                columns: table => new
                {
                    LinkId = table.Column<Guid>(type: "char(36)", nullable: false),
                    Provider = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false),
                    Subject = table.Column<string>(type: "varchar(450)", maxLength: 450, nullable: false),
                    LinkedAtUtc = table.Column<DateTimeOffset>(type: "datetime(6)", nullable: false),
                    UnlinkedAtUtc = table.Column<DateTimeOffset>(type: "datetime(6)", nullable: true),
                    ActiveMarker = table.Column<int>(type: "int", nullable: true, computedColumnSql: "CASE WHEN UnlinkedAtUtc IS NULL THEN 1 ELSE NULL END", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FederatedIdentityLinks", x => x.LinkId);
                    table.ForeignKey(
                        name: "FK_FederatedIdentityLinks_FederatedIdentities_Provider_Subject",
                        columns: x => new { x.Provider, x.Subject },
                        principalTable: "FederatedIdentities",
                        principalColumns: new[] { "Provider", "Subject" },
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.Sql("""
                INSERT INTO FederatedIdentityLinks (LinkId, Provider, Subject, LinkedAtUtc, UnlinkedAtUtc)
                SELECT UUID(), Provider, Subject, UTC_TIMESTAMP(6), NULL
                FROM FederatedIdentities;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_AuthFederatedIdentityLinks_History",
                table: "FederatedIdentityLinks",
                columns: new[] { "Provider", "Subject", "LinkedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_AuthFederatedIdentityLinks_Active",
                table: "FederatedIdentityLinks",
                columns: new[] { "Provider", "Subject", "ActiveMarker" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_FederatedIdentities_Users_UserId",
                table: "FederatedIdentities",
                column: "UserId",
                principalTable: "Users",
                principalColumn: "UserId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.Sql("""
                CREATE TRIGGER TR_FederatedIdentities_ProtectUpdate BEFORE UPDATE ON FederatedIdentities
                FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Federated identity ownership is permanent and cannot be modified';
                """);
            migrationBuilder.Sql("""
                CREATE TRIGGER TR_FederatedIdentities_ProtectDelete BEFORE DELETE ON FederatedIdentities
                FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Federated identity ownership is permanent and cannot be deleted';
                """);
            migrationBuilder.Sql("""
                CREATE TRIGGER TR_FederatedIdentityLinks_ProtectUpdate BEFORE UPDATE ON FederatedIdentityLinks
                FOR EACH ROW
                BEGIN
                    IF OLD.UnlinkedAtUtc IS NOT NULL OR NEW.UnlinkedAtUtc IS NULL
                       OR NOT (OLD.LinkId <=> NEW.LinkId) OR NOT (OLD.Provider <=> NEW.Provider)
                       OR NOT (OLD.Subject <=> NEW.Subject) OR NOT (OLD.LinkedAtUtc <=> NEW.LinkedAtUtc) THEN
                        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Federated identity link history is immutable except for one-way unlink';
                    END IF;
                END;
                """);
            migrationBuilder.Sql("""
                CREATE TRIGGER TR_FederatedIdentityLinks_ProtectDelete BEFORE DELETE ON FederatedIdentityLinks
                FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Federated identity link history cannot be deleted';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS TR_FederatedIdentityLinks_ProtectDelete;");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS TR_FederatedIdentityLinks_ProtectUpdate;");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS TR_FederatedIdentities_ProtectDelete;");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS TR_FederatedIdentities_ProtectUpdate;");

            migrationBuilder.DropForeignKey(
                name: "FK_FederatedIdentities_Users_UserId",
                table: "FederatedIdentities");

            migrationBuilder.DropTable(
                name: "FederatedIdentityLinks");

            migrationBuilder.AddForeignKey(
                name: "FK_FederatedIdentities_Users_UserId",
                table: "FederatedIdentities",
                column: "UserId",
                principalTable: "Users",
                principalColumn: "UserId",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
