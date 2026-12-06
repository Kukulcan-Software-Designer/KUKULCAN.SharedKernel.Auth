using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KUKULCAN.SharedKernel.Auth.Migrations.PostgreSQL.Migrations
{
    /// <inheritdoc />
    public partial class AddRbacAuthorization : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Actors",
                schema: "Auth",
                columns: table => new
                {
                    ActorId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorType = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: true),
                    Code = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Actors", x => x.ActorId);
                    table.ForeignKey(
                        name: "FK_Actors_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "Auth",
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Modules",
                schema: "Auth",
                columns: table => new
                {
                    ModuleId = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Modules", x => x.ModuleId);
                });

            migrationBuilder.CreateTable(
                name: "BusinessRoles",
                schema: "Auth",
                columns: table => new
                {
                    RoleId = table.Column<Guid>(type: "uuid", nullable: false),
                    ModuleId = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BusinessRoles", x => x.RoleId);
                    table.UniqueConstraint("AK_BusinessRoles_RoleId_ModuleId", x => new { x.RoleId, x.ModuleId });
                    table.ForeignKey(
                        name: "FK_BusinessRoles_Modules_ModuleId",
                        column: x => x.ModuleId,
                        principalSchema: "Auth",
                        principalTable: "Modules",
                        principalColumn: "ModuleId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Permissions",
                schema: "Auth",
                columns: table => new
                {
                    PermissionId = table.Column<Guid>(type: "uuid", nullable: false),
                    ModuleId = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Permissions", x => x.PermissionId);
                    table.UniqueConstraint("AK_Permissions_PermissionId_ModuleId", x => new { x.PermissionId, x.ModuleId });
                    table.ForeignKey(
                        name: "FK_Permissions_Modules_ModuleId",
                        column: x => x.ModuleId,
                        principalSchema: "Auth",
                        principalTable: "Modules",
                        principalColumn: "ModuleId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RoleAssignments",
                schema: "Auth",
                columns: table => new
                {
                    AssignmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    RoleId = table.Column<Guid>(type: "uuid", nullable: false),
                    AssignedByActorId = table.Column<Guid>(type: "uuid", nullable: false),
                    AssignedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    AssignmentReason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    ExpiresAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    RevokedByActorId = table.Column<Guid>(type: "uuid", nullable: true),
                    RevokedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    RevocationReason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoleAssignments", x => x.AssignmentId);
                    table.ForeignKey(
                        name: "FK_RoleAssignments_Actors_AssignedByActorId",
                        column: x => x.AssignedByActorId,
                        principalSchema: "Auth",
                        principalTable: "Actors",
                        principalColumn: "ActorId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RoleAssignments_Actors_RevokedByActorId",
                        column: x => x.RevokedByActorId,
                        principalSchema: "Auth",
                        principalTable: "Actors",
                        principalColumn: "ActorId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RoleAssignments_BusinessRoles_RoleId",
                        column: x => x.RoleId,
                        principalSchema: "Auth",
                        principalTable: "BusinessRoles",
                        principalColumn: "RoleId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RoleAssignments_TenantMemberships_UserId_TenantId",
                        columns: x => new { x.UserId, x.TenantId },
                        principalSchema: "Auth",
                        principalTable: "TenantMemberships",
                        principalColumns: new[] { "UserId", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BusinessRolePermissions",
                schema: "Auth",
                columns: table => new
                {
                    RoleId = table.Column<Guid>(type: "uuid", nullable: false),
                    PermissionId = table.Column<Guid>(type: "uuid", nullable: false),
                    ModuleId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BusinessRolePermissions", x => new { x.RoleId, x.PermissionId });
                    table.ForeignKey(
                        name: "FK_BusinessRolePermissions_BusinessRoles_RoleId_ModuleId",
                        columns: x => new { x.RoleId, x.ModuleId },
                        principalSchema: "Auth",
                        principalTable: "BusinessRoles",
                        principalColumns: new[] { "RoleId", "ModuleId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BusinessRolePermissions_Permissions_PermissionId_ModuleId",
                        columns: x => new { x.PermissionId, x.ModuleId },
                        principalSchema: "Auth",
                        principalTable: "Permissions",
                        principalColumns: new[] { "PermissionId", "ModuleId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Actors_Code",
                schema: "Auth",
                table: "Actors",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_AuthActors_UserId",
                schema: "Auth",
                table: "Actors",
                column: "UserId",
                unique: true,
                filter: "\"UserId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_BusinessRolePermissions_PermissionId_ModuleId",
                schema: "Auth",
                table: "BusinessRolePermissions",
                columns: new[] { "PermissionId", "ModuleId" });

            migrationBuilder.CreateIndex(
                name: "IX_BusinessRolePermissions_RoleId_ModuleId",
                schema: "Auth",
                table: "BusinessRolePermissions",
                columns: new[] { "RoleId", "ModuleId" });

            migrationBuilder.CreateIndex(
                name: "IX_BusinessRoles_ModuleId_Code",
                schema: "Auth",
                table: "BusinessRoles",
                columns: new[] { "ModuleId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Modules_Code",
                schema: "Auth",
                table: "Modules",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Permissions_ModuleId_Code",
                schema: "Auth",
                table: "Permissions",
                columns: new[] { "ModuleId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RoleAssignments_AssignedByActorId",
                schema: "Auth",
                table: "RoleAssignments",
                column: "AssignedByActorId");

            migrationBuilder.CreateIndex(
                name: "IX_RoleAssignments_RevokedByActorId",
                schema: "Auth",
                table: "RoleAssignments",
                column: "RevokedByActorId");

            migrationBuilder.CreateIndex(
                name: "IX_RoleAssignments_RoleId",
                schema: "Auth",
                table: "RoleAssignments",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "UX_AuthRoleAssignments_NonRevoked",
                schema: "Auth",
                table: "RoleAssignments",
                columns: new[] { "UserId", "TenantId", "RoleId" },
                unique: true,
                filter: "\"RevokedAtUtc\" IS NULL");
        migrationBuilder.Sql("""
            INSERT INTO "Auth"."Actors" ("ActorId", "ActorType", "UserId", "Code", "Name", "IsActive")
            SELECT "UserId", 'HUMAN', "UserId", 'HUMAN_' || REPLACE("UserId"::text, '-', ''), "Email", TRUE
            FROM "Auth"."Users";
            INSERT INTO "Auth"."Actors" ("ActorId", "ActorType", "UserId", "Code", "Name", "IsActive")
            VALUES ('00000000-0000-0000-0000-000000000001', 'SYSTEM', NULL, 'AUTH.SYSTEM', 'Auth internal system', TRUE);

            INSERT INTO "Auth"."Modules" ("ModuleId", "Code", "Name", "Description", "IsActive")
            VALUES ('10000000-0000-0000-0000-000000000001', 'AUTH', 'Authorization', 'KUKULCAN authorization administration', TRUE);
            INSERT INTO "Auth"."Permissions" ("PermissionId", "ModuleId", "Code", "Name", "Description", "IsActive") VALUES
                ('30000000-0000-0000-0000-000000000001', '10000000-0000-0000-0000-000000000001', 'AUTH.MODULE.MANAGE', 'Manage modules', NULL, TRUE),
                ('30000000-0000-0000-0000-000000000002', '10000000-0000-0000-0000-000000000001', 'AUTH.PERMISSION.MANAGE', 'Manage permissions', NULL, TRUE),
                ('30000000-0000-0000-0000-000000000003', '10000000-0000-0000-0000-000000000001', 'AUTH.ROLE.MANAGE', 'Manage roles', NULL, TRUE),
                ('30000000-0000-0000-0000-000000000004', '10000000-0000-0000-0000-000000000001', 'AUTH.ROLE_ASSIGNMENT.READ', 'Read role assignments', NULL, TRUE),
                ('30000000-0000-0000-0000-000000000005', '10000000-0000-0000-0000-000000000001', 'AUTH.ROLE_ASSIGNMENT.ASSIGN', 'Assign roles', NULL, TRUE),
                ('30000000-0000-0000-0000-000000000006', '10000000-0000-0000-0000-000000000001', 'AUTH.ROLE_ASSIGNMENT.REVOKE', 'Revoke role assignments', NULL, TRUE);
            INSERT INTO "Auth"."BusinessRoles" ("RoleId", "ModuleId", "Code", "Name", "Description", "IsActive")
            VALUES ('20000000-0000-0000-0000-000000000001', '10000000-0000-0000-0000-000000000001', 'AUTH.ADMIN', 'Authorization administrator', 'Administrative role for the AUTH module', TRUE);
            INSERT INTO "Auth"."BusinessRolePermissions" ("RoleId", "PermissionId", "ModuleId") VALUES
                ('20000000-0000-0000-0000-000000000001', '30000000-0000-0000-0000-000000000001', '10000000-0000-0000-0000-000000000001'),
                ('20000000-0000-0000-0000-000000000001', '30000000-0000-0000-0000-000000000002', '10000000-0000-0000-0000-000000000001'),
                ('20000000-0000-0000-0000-000000000001', '30000000-0000-0000-0000-000000000003', '10000000-0000-0000-0000-000000000001'),
                ('20000000-0000-0000-0000-000000000001', '30000000-0000-0000-0000-000000000004', '10000000-0000-0000-0000-000000000001'),
                ('20000000-0000-0000-0000-000000000001', '30000000-0000-0000-0000-000000000005', '10000000-0000-0000-0000-000000000001'),
                ('20000000-0000-0000-0000-000000000001', '30000000-0000-0000-0000-000000000006', '10000000-0000-0000-0000-000000000001');

            ALTER TABLE "Auth"."Actors" ADD CONSTRAINT "CK_AuthActors_TypeUser" CHECK (
                ("ActorType" = 'HUMAN' AND "UserId" IS NOT NULL AND "ActorId" = "UserId") OR
                ("ActorType" IN ('SERVICE', 'SYSTEM') AND "UserId" IS NULL));
            ALTER TABLE "Auth"."RoleAssignments" ADD CONSTRAINT "CK_AuthRoleAssignments_RevocationPair" CHECK (
                ("RevokedAtUtc" IS NULL AND "RevokedByActorId" IS NULL) OR
                ("RevokedAtUtc" IS NOT NULL AND "RevokedByActorId" IS NOT NULL));
            ALTER TABLE "Auth"."Modules" ADD CONSTRAINT "CK_AuthModules_Code_Format"
                CHECK (("Code" COLLATE "C") ~ '^[A-Z]+(_[A-Z]+)*([.][A-Z]+(_[A-Z]+)*)*$');
            ALTER TABLE "Auth"."Permissions" ADD CONSTRAINT "CK_AuthPermissions_Code_Format"
                CHECK (("Code" COLLATE "C") ~ '^[A-Z]+(_[A-Z]+)*([.][A-Z]+(_[A-Z]+)*)*$');
            ALTER TABLE "Auth"."BusinessRoles" ADD CONSTRAINT "CK_AuthBusinessRoles_Code_Format"
                CHECK (("Code" COLLATE "C") ~ '^[A-Z]+(_[A-Z]+)*([.][A-Z]+(_[A-Z]+)*)*$');

            CREATE FUNCTION "Auth"."ProtectRoleAssignmentHistory"() RETURNS trigger
            LANGUAGE plpgsql AS $$
            BEGIN
                IF TG_OP = 'DELETE' THEN
                    RAISE EXCEPTION 'Role assignment history cannot be deleted' USING ERRCODE = '55000';
                END IF;
                IF OLD."RevokedAtUtc" IS NOT NULL OR NEW."RevokedAtUtc" IS NULL OR NEW."RevokedByActorId" IS NULL THEN
                    RAISE EXCEPTION 'Only one logical revocation is allowed for a role assignment' USING ERRCODE = '55000';
                END IF;
                IF (to_jsonb(NEW) - 'RevokedAtUtc' - 'RevokedByActorId' - 'RevocationReason')
                   IS DISTINCT FROM
                   (to_jsonb(OLD) - 'RevokedAtUtc' - 'RevokedByActorId' - 'RevocationReason') THEN
                    RAISE EXCEPTION 'Original role assignment data is immutable' USING ERRCODE = '55000';
                END IF;
                RETURN NEW;
            END;
            $$;
            CREATE TRIGGER "TR_RoleAssignments_ProtectHistory"
            BEFORE UPDATE OR DELETE ON "Auth"."RoleAssignments"
            FOR EACH ROW EXECUTE FUNCTION "Auth"."ProtectRoleAssignmentHistory"();
            """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
        migrationBuilder.Sql("""
            DROP TRIGGER IF EXISTS "TR_RoleAssignments_ProtectHistory" ON "Auth"."RoleAssignments";
            DROP FUNCTION IF EXISTS "Auth"."ProtectRoleAssignmentHistory"();
            """);
            migrationBuilder.DropTable(
                name: "BusinessRolePermissions",
                schema: "Auth");

            migrationBuilder.DropTable(
                name: "RoleAssignments",
                schema: "Auth");

            migrationBuilder.DropTable(
                name: "Permissions",
                schema: "Auth");

            migrationBuilder.DropTable(
                name: "Actors",
                schema: "Auth");

            migrationBuilder.DropTable(
                name: "BusinessRoles",
                schema: "Auth");

            migrationBuilder.DropTable(
                name: "Modules",
                schema: "Auth");
        }
    }
}
