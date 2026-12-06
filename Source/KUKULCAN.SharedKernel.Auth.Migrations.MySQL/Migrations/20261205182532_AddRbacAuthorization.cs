using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KUKULCAN.SharedKernel.Auth.Migrations.MySQL.Migrations
{
    /// <inheritdoc />
    public partial class AddRbacAuthorization : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Actors",
                columns: table => new
                {
                    ActorId = table.Column<Guid>(type: "char(36)", nullable: false),
                    ActorType = table.Column<string>(type: "varchar(16)", maxLength: 16, nullable: false),
                    UserId = table.Column<Guid>(type: "char(36)", nullable: true),
                    Code = table.Column<string>(type: "varchar(128)", maxLength: 128, nullable: false),
                    Name = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true),
                    IsActive = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Actors", x => x.ActorId);
                    table.ForeignKey(
                        name: "FK_Actors_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "Modules",
                columns: table => new
                {
                    ModuleId = table.Column<Guid>(type: "char(36)", nullable: false),
                    Code = table.Column<string>(type: "varchar(128)", maxLength: 128, nullable: false),
                    Name = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: true),
                    IsActive = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Modules", x => x.ModuleId);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "BusinessRoles",
                columns: table => new
                {
                    RoleId = table.Column<Guid>(type: "char(36)", nullable: false),
                    ModuleId = table.Column<Guid>(type: "char(36)", nullable: false),
                    Code = table.Column<string>(type: "varchar(128)", maxLength: 128, nullable: false),
                    Name = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: true),
                    IsActive = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BusinessRoles", x => x.RoleId);
                    table.UniqueConstraint("AK_BusinessRoles_RoleId_ModuleId", x => new { x.RoleId, x.ModuleId });
                    table.ForeignKey(
                        name: "FK_BusinessRoles_Modules_ModuleId",
                        column: x => x.ModuleId,
                        principalTable: "Modules",
                        principalColumn: "ModuleId",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "Permissions",
                columns: table => new
                {
                    PermissionId = table.Column<Guid>(type: "char(36)", nullable: false),
                    ModuleId = table.Column<Guid>(type: "char(36)", nullable: false),
                    Code = table.Column<string>(type: "varchar(128)", maxLength: 128, nullable: false),
                    Name = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: true),
                    IsActive = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Permissions", x => x.PermissionId);
                    table.UniqueConstraint("AK_Permissions_PermissionId_ModuleId", x => new { x.PermissionId, x.ModuleId });
                    table.ForeignKey(
                        name: "FK_Permissions_Modules_ModuleId",
                        column: x => x.ModuleId,
                        principalTable: "Modules",
                        principalColumn: "ModuleId",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "RoleAssignments",
                columns: table => new
                {
                    AssignmentId = table.Column<Guid>(type: "char(36)", nullable: false),
                    UserId = table.Column<Guid>(type: "char(36)", nullable: false),
                    TenantId = table.Column<Guid>(type: "char(36)", nullable: false),
                    RoleId = table.Column<Guid>(type: "char(36)", nullable: false),
                    AssignedByActorId = table.Column<Guid>(type: "char(36)", nullable: false),
                    AssignedAtUtc = table.Column<DateTimeOffset>(type: "datetime(6)", nullable: false),
                    AssignmentReason = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: true),
                    ExpiresAtUtc = table.Column<DateTimeOffset>(type: "datetime(6)", nullable: true),
                    RevokedByActorId = table.Column<Guid>(type: "char(36)", nullable: true),
                    RevokedAtUtc = table.Column<DateTimeOffset>(type: "datetime(6)", nullable: true),
                    RevocationReason = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: true),
                    NonRevokedMarker = table.Column<int>(type: "int", nullable: true, computedColumnSql: "CASE WHEN RevokedAtUtc IS NULL THEN 1 ELSE NULL END", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoleAssignments", x => x.AssignmentId);
                    table.ForeignKey(
                        name: "FK_RoleAssignments_Actors_AssignedByActorId",
                        column: x => x.AssignedByActorId,
                        principalTable: "Actors",
                        principalColumn: "ActorId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RoleAssignments_Actors_RevokedByActorId",
                        column: x => x.RevokedByActorId,
                        principalTable: "Actors",
                        principalColumn: "ActorId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RoleAssignments_BusinessRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "BusinessRoles",
                        principalColumn: "RoleId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RoleAssignments_TenantMemberships_UserId_TenantId",
                        columns: x => new { x.UserId, x.TenantId },
                        principalTable: "TenantMemberships",
                        principalColumns: new[] { "UserId", "TenantId" },
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "BusinessRolePermissions",
                columns: table => new
                {
                    RoleId = table.Column<Guid>(type: "char(36)", nullable: false),
                    PermissionId = table.Column<Guid>(type: "char(36)", nullable: false),
                    ModuleId = table.Column<Guid>(type: "char(36)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BusinessRolePermissions", x => new { x.RoleId, x.PermissionId });
                    table.ForeignKey(
                        name: "FK_BusinessRolePermissions_BusinessRoles_RoleId_ModuleId",
                        columns: x => new { x.RoleId, x.ModuleId },
                        principalTable: "BusinessRoles",
                        principalColumns: new[] { "RoleId", "ModuleId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BusinessRolePermissions_Permissions_PermissionId_ModuleId",
                        columns: x => new { x.PermissionId, x.ModuleId },
                        principalTable: "Permissions",
                        principalColumns: new[] { "PermissionId", "ModuleId" },
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_Actors_Code",
                table: "Actors",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_AuthActors_UserId",
                table: "Actors",
                column: "UserId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BusinessRolePermissions_PermissionId_ModuleId",
                table: "BusinessRolePermissions",
                columns: new[] { "PermissionId", "ModuleId" });

            migrationBuilder.CreateIndex(
                name: "IX_BusinessRolePermissions_RoleId_ModuleId",
                table: "BusinessRolePermissions",
                columns: new[] { "RoleId", "ModuleId" });

            migrationBuilder.CreateIndex(
                name: "IX_BusinessRoles_ModuleId_Code",
                table: "BusinessRoles",
                columns: new[] { "ModuleId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Modules_Code",
                table: "Modules",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Permissions_ModuleId_Code",
                table: "Permissions",
                columns: new[] { "ModuleId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RoleAssignments_AssignedByActorId",
                table: "RoleAssignments",
                column: "AssignedByActorId");

            migrationBuilder.CreateIndex(
                name: "IX_RoleAssignments_RevokedByActorId",
                table: "RoleAssignments",
                column: "RevokedByActorId");

            migrationBuilder.CreateIndex(
                name: "IX_RoleAssignments_RoleId",
                table: "RoleAssignments",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "UX_AuthRoleAssignments_NonRevoked",
                table: "RoleAssignments",
                columns: new[] { "UserId", "TenantId", "RoleId", "NonRevokedMarker" },
                unique: true);
        migrationBuilder.Sql("""
            INSERT INTO Actors (ActorId, ActorType, UserId, Code, Name, IsActive)
            SELECT UserId, 'HUMAN', UserId, CONCAT('HUMAN_', REPLACE(CAST(UserId AS CHAR(36)), '-', '')), Email, 1 FROM Users;
            """);
        migrationBuilder.Sql("""
            INSERT INTO Actors (ActorId, ActorType, UserId, Code, Name, IsActive)
            VALUES ('00000000-0000-0000-0000-000000000001', 'SYSTEM', NULL, 'AUTH.SYSTEM', 'Auth internal system', 1);
            """);
        migrationBuilder.Sql("INSERT INTO Modules (ModuleId, Code, Name, Description, IsActive) VALUES ('10000000-0000-0000-0000-000000000001', 'AUTH', 'Authorization', 'KUKULCAN authorization administration', 1);");
        migrationBuilder.Sql("INSERT INTO Permissions (PermissionId, ModuleId, Code, Name, Description, IsActive) VALUES ('30000000-0000-0000-0000-000000000001', '10000000-0000-0000-0000-000000000001', 'AUTH.MODULE.MANAGE', 'Manage modules', NULL, 1), ('30000000-0000-0000-0000-000000000002', '10000000-0000-0000-0000-000000000001', 'AUTH.PERMISSION.MANAGE', 'Manage permissions', NULL, 1), ('30000000-0000-0000-0000-000000000003', '10000000-0000-0000-0000-000000000001', 'AUTH.ROLE.MANAGE', 'Manage roles', NULL, 1), ('30000000-0000-0000-0000-000000000004', '10000000-0000-0000-0000-000000000001', 'AUTH.ROLE_ASSIGNMENT.READ', 'Read role assignments', NULL, 1), ('30000000-0000-0000-0000-000000000005', '10000000-0000-0000-0000-000000000001', 'AUTH.ROLE_ASSIGNMENT.ASSIGN', 'Assign roles', NULL, 1), ('30000000-0000-0000-0000-000000000006', '10000000-0000-0000-0000-000000000001', 'AUTH.ROLE_ASSIGNMENT.REVOKE', 'Revoke role assignments', NULL, 1);");
        migrationBuilder.Sql("INSERT INTO BusinessRoles (RoleId, ModuleId, Code, Name, Description, IsActive) VALUES ('20000000-0000-0000-0000-000000000001', '10000000-0000-0000-0000-000000000001', 'AUTH.ADMIN', 'Authorization administrator', 'Administrative role for the AUTH module', 1);");
        migrationBuilder.Sql("INSERT INTO BusinessRolePermissions (RoleId, PermissionId, ModuleId) VALUES ('20000000-0000-0000-0000-000000000001', '30000000-0000-0000-0000-000000000001', '10000000-0000-0000-0000-000000000001'), ('20000000-0000-0000-0000-000000000001', '30000000-0000-0000-0000-000000000002', '10000000-0000-0000-0000-000000000001'), ('20000000-0000-0000-0000-000000000001', '30000000-0000-0000-0000-000000000003', '10000000-0000-0000-0000-000000000001'), ('20000000-0000-0000-0000-000000000001', '30000000-0000-0000-0000-000000000004', '10000000-0000-0000-0000-000000000001'), ('20000000-0000-0000-0000-000000000001', '30000000-0000-0000-0000-000000000005', '10000000-0000-0000-0000-000000000001'), ('20000000-0000-0000-0000-000000000001', '30000000-0000-0000-0000-000000000006', '10000000-0000-0000-0000-000000000001');");
        migrationBuilder.Sql("ALTER TABLE Actors ADD CONSTRAINT CK_AuthActors_TypeUser CHECK ((ActorType = 'HUMAN' AND UserId IS NOT NULL AND ActorId = UserId) OR (ActorType IN ('SERVICE', 'SYSTEM') AND UserId IS NULL));");
        migrationBuilder.Sql("ALTER TABLE RoleAssignments ADD CONSTRAINT CK_AuthRoleAssignments_RevocationPair CHECK ((RevokedAtUtc IS NULL AND RevokedByActorId IS NULL) OR (RevokedAtUtc IS NOT NULL AND RevokedByActorId IS NOT NULL));");
        migrationBuilder.Sql("ALTER TABLE Modules ADD CONSTRAINT CK_AuthModules_Code_Format CHECK (REGEXP_LIKE(Code, '^[A-Z]+(_[A-Z]+)*([.][A-Z]+(_[A-Z]+)*)*$', 'c'));");
        migrationBuilder.Sql("ALTER TABLE Permissions ADD CONSTRAINT CK_AuthPermissions_Code_Format CHECK (REGEXP_LIKE(Code, '^[A-Z]+(_[A-Z]+)*([.][A-Z]+(_[A-Z]+)*)*$', 'c'));");
        migrationBuilder.Sql("ALTER TABLE BusinessRoles ADD CONSTRAINT CK_AuthBusinessRoles_Code_Format CHECK (REGEXP_LIKE(Code, '^[A-Z]+(_[A-Z]+)*([.][A-Z]+(_[A-Z]+)*)*$', 'c'));");

        migrationBuilder.Sql("""
            CREATE TRIGGER TR_RoleAssignments_ProtectUpdate BEFORE UPDATE ON RoleAssignments
            FOR EACH ROW BEGIN
                IF OLD.RevokedAtUtc IS NOT NULL OR NEW.RevokedAtUtc IS NULL OR NEW.RevokedByActorId IS NULL
                   OR NOT (OLD.AssignmentId <=> NEW.AssignmentId)
                   OR NOT (OLD.UserId <=> NEW.UserId)
                   OR NOT (OLD.TenantId <=> NEW.TenantId)
                   OR NOT (OLD.RoleId <=> NEW.RoleId)
                   OR NOT (OLD.AssignedByActorId <=> NEW.AssignedByActorId)
                   OR NOT (OLD.AssignedAtUtc <=> NEW.AssignedAtUtc)
                   OR NOT (OLD.AssignmentReason <=> NEW.AssignmentReason)
                   OR NOT (OLD.ExpiresAtUtc <=> NEW.ExpiresAtUtc) THEN
                    SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Role assignment history is immutable except for one logical revocation';
                END IF;
            END;
            """);
        migrationBuilder.Sql("""
            CREATE TRIGGER TR_RoleAssignments_ProtectDelete BEFORE DELETE ON RoleAssignments
            FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Role assignment history cannot be deleted';
            """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS TR_RoleAssignments_ProtectUpdate;");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS TR_RoleAssignments_ProtectDelete;");
            migrationBuilder.DropTable(
                name: "BusinessRolePermissions");

            migrationBuilder.DropTable(
                name: "RoleAssignments");

            migrationBuilder.DropTable(
                name: "Permissions");

            migrationBuilder.DropTable(
                name: "Actors");

            migrationBuilder.DropTable(
                name: "BusinessRoles");

            migrationBuilder.DropTable(
                name: "Modules");
        }
    }
}
