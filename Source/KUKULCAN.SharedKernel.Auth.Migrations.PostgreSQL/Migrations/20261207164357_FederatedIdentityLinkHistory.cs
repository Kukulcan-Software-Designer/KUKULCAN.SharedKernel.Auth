using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KUKULCAN.SharedKernel.Auth.Migrations.PostgreSQL.Migrations
{
    /// <inheritdoc />
    public partial class FederatedIdentityLinkHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_FederatedIdentities_Users_UserId",
                schema: "Auth",
                table: "FederatedIdentities");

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

            migrationBuilder.Sql("""
                INSERT INTO "Auth"."FederatedIdentityLinks" ("LinkId", "Provider", "Subject", "LinkedAtUtc", "UnlinkedAtUtc")
                SELECT gen_random_uuid(), "Provider", "Subject", CURRENT_TIMESTAMP, NULL
                FROM "Auth"."FederatedIdentities";
                """);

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

            migrationBuilder.AddForeignKey(
                name: "FK_FederatedIdentities_Users_UserId",
                schema: "Auth",
                table: "FederatedIdentities",
                column: "UserId",
                principalSchema: "Auth",
                principalTable: "Users",
                principalColumn: "UserId",
                onDelete: ReferentialAction.Restrict);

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

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER IF EXISTS "TR_FederatedIdentityLinks_ProtectHistory" ON "Auth"."FederatedIdentityLinks";
                DROP FUNCTION IF EXISTS "Auth"."fn_protect_federated_identity_link_history"();
                DROP TRIGGER IF EXISTS "TR_FederatedIdentities_ProtectOwner" ON "Auth"."FederatedIdentities";
                DROP FUNCTION IF EXISTS "Auth"."fn_protect_federated_identity_owner"();
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_FederatedIdentities_Users_UserId",
                schema: "Auth",
                table: "FederatedIdentities");

            migrationBuilder.DropTable(
                name: "FederatedIdentityLinks",
                schema: "Auth");

            migrationBuilder.AddForeignKey(
                name: "FK_FederatedIdentities_Users_UserId",
                schema: "Auth",
                table: "FederatedIdentities",
                column: "UserId",
                principalSchema: "Auth",
                principalTable: "Users",
                principalColumn: "UserId",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
