using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KUKULCAN.SharedKernel.Auth.Migrations.PostgreSQL.Migrations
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

            migrationBuilder.Sql("""
                DROP FUNCTION IF EXISTS "Auth"."fn_protect_federated_identity_link_history"();
                DROP FUNCTION IF EXISTS "Auth"."fn_protect_federated_identity_owner"();
                """);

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
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "FederatedIdentities",
                schema: "Auth",
                columns: table => new
                {
                    Provider = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Subject = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false)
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
                    LinkId = table.Column<Guid>(type: "uuid", nullable: false),
                    Provider = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Subject = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    LinkedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UnlinkedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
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
                filter: "\"UnlinkedAtUtc\" IS NULL");

            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION "Auth"."fn_protect_federated_identity_owner"()
                RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    RAISE EXCEPTION 'Federated identity ownership is permanent and cannot be modified or deleted';
                END;
                $$;
                CREATE TRIGGER "TR_FederatedIdentities_ProtectOwner"
                BEFORE UPDATE OR DELETE ON "Auth"."FederatedIdentities"
                FOR EACH ROW EXECUTE FUNCTION "Auth"."fn_protect_federated_identity_owner"();

                CREATE OR REPLACE FUNCTION "Auth"."fn_protect_federated_identity_link_history"()
                RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    IF TG_OP = 'DELETE' THEN
                        RAISE EXCEPTION 'Federated identity link history cannot be deleted';
                    END IF;
                    IF OLD."UnlinkedAtUtc" IS NOT NULL OR NEW."UnlinkedAtUtc" IS NULL
                       OR ROW(OLD."LinkId", OLD."Provider", OLD."Subject", OLD."LinkedAtUtc")
                          IS DISTINCT FROM ROW(NEW."LinkId", NEW."Provider", NEW."Subject", NEW."LinkedAtUtc") THEN
                        RAISE EXCEPTION 'Federated identity link history is immutable except for one-way unlink';
                    END IF;
                    RETURN NEW;
                END;
                $$;
                CREATE TRIGGER "TR_FederatedIdentityLinks_ProtectHistory"
                BEFORE UPDATE OR DELETE ON "Auth"."FederatedIdentityLinks"
                FOR EACH ROW EXECUTE FUNCTION "Auth"."fn_protect_federated_identity_link_history"();
                """);
        }
    }
}
