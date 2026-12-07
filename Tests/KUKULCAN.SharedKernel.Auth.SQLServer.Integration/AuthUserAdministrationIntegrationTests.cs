using KUKULCAN.SharedKernel.Abstractions;
using KUKULCAN.SharedKernel.Auth.Administration;
using KUKULCAN.SharedKernel.Auth.Authorization;
using KUKULCAN.SharedKernel.Auth.Entities;
using KUKULCAN.SharedKernel.Auth.Persistence;
using KUKULCAN.SharedKernel.Database.Configuration;
using KUKULCAN.SharedKernel.DomainEvents.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;
using Moq;
using NUnit.Framework;

namespace KUKULCAN.SharedKernel.Auth.SQLServer.Integration;

[TestFixture]
[NonParallelizable]
public sealed class AuthUserAdministrationIntegrationTests
{
    private static readonly Guid AuthModuleId = Guid.Parse("10000000-0000-0000-0000-000000000001");
    private static readonly Guid AuthAdminRoleId = Guid.Parse("20000000-0000-0000-0000-000000000001");
    private static readonly Guid SystemActorId = Guid.Parse("00000000-0000-0000-0000-000000000001");

    [Test]
    public async Task UserAdministration_PerformsAllLifecycleTransitionsAndRetainsHistory()
    {
        var tenantId = Guid.NewGuid();
        var administratorId = Guid.NewGuid();
        var targetUserId = Guid.NewGuid();
        var now = new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);
        var clock = new Mock<IClock>(MockBehavior.Strict);
        clock.Setup(value => value.UtcNow).Returns(() => now);
        var tenant = new TestTenantContext(tenantId);
        var connectionString = CreateIsolatedConnectionString();
        await using var db = CreateContext(tenant, clock.Object, connectionString);
        await db.Database.EnsureDeletedAsync();
        await db.Database.MigrateAsync();

        db.Users.AddRange(
            new AuthUserEntity { UserId = administratorId, Email = $"admin-{Guid.NewGuid():N}@identity.test", PasswordHash = "admin-hash" },
            new AuthUserEntity { UserId = targetUserId, Email = $"target-{Guid.NewGuid():N}@identity.test", PasswordHash = "target-hash" });
        db.TenantMemberships.AddRange(
            new AuthTenantMembershipEntity { UserId = administratorId, TenantId = tenantId },
            new AuthTenantMembershipEntity { UserId = targetUserId, TenantId = tenantId });
        var manage = await db.Permissions.SingleAsync(value => value.Code == "AUTH.USERS.MANAGE");
        var restore = await db.Permissions.SingleAsync(value => value.Code == "AUTH.USERS.RESTORE");
        db.BusinessRolePermissions.AddRange(
            new AuthBusinessRolePermissionEntity { RoleId = AuthAdminRoleId, PermissionId = manage.PermissionId, ModuleId = AuthModuleId },
            new AuthBusinessRolePermissionEntity { RoleId = AuthAdminRoleId, PermissionId = restore.PermissionId, ModuleId = AuthModuleId });
        await db.SaveChangesAsync();

        db.RoleAssignments.Add(new AuthRoleAssignmentEntity
        {
            AssignmentId = Guid.NewGuid(), UserId = administratorId, TenantId = tenantId,
            RoleId = AuthAdminRoleId, AssignedByActorId = SystemActorId, AssignedAtUtc = now
        });
        await db.SaveChangesAsync();

        var actorContext = new Mock<IAuthActorContext>(MockBehavior.Strict);
        actorContext.Setup(value => value.ActorId).Returns(administratorId);
        var authorization = new AuthAuthorizationService(db, tenant, clock.Object);
        var service = new AuthUserAdministrationService(db, tenant, actorContext.Object, authorization, clock.Object);

        await service.DeactivateAsync(targetUserId, "  temporary suspension  ");
        now = now.AddSeconds(1);
        var target = await db.Users.SingleAsync(value => value.UserId == targetUserId);
        Assert.That(target.IsActive, Is.False);
        Assert.That(target.DeletedAtUtc, Is.Null);

        await service.ReactivateAsync(targetUserId);
        Assert.That(target.IsActive, Is.True);

        now = now.AddMinutes(1);
        await service.DeleteAsync(targetUserId, "account removal");
        Assert.That(target.IsActive, Is.False);
        Assert.That(target.DeletedAtUtc, Is.EqualTo(now));
        Assert.That(await db.TenantMemberships.AnyAsync(value => value.UserId == targetUserId), Is.True);

        now = now.AddMinutes(1);
        await service.RestoreAsync(targetUserId, "approved recovery");
        Assert.That(target.IsActive, Is.False);
        Assert.That(target.DeletedAtUtc, Is.Null);
        Assert.That(await db.TenantMemberships.AnyAsync(value => value.UserId == targetUserId), Is.True);
        await Assert.ThrowsAsync<AuthUserLifecycleConflictException>(async () => await service.RestoreAsync(targetUserId));

        var rejectedEvent = await db.IdentityAuditEvents.AsNoTracking()
            .SingleAsync(value => value.UserId == targetUserId && value.Result == "Rejected");
        Assert.That(rejectedEvent.Operation, Is.EqualTo("ACCOUNT.RESTORED"));
        Assert.That(rejectedEvent.Reason, Is.EqualTo(nameof(AuthUserLifecycleConflictException)));

        var events = await db.IdentityAuditEvents.AsNoTracking()
            .Where(value => value.UserId == targetUserId && value.Result == "Succeeded")
            .OrderBy(value => value.OccurredAtUtc)
            .ToListAsync();
        Assert.That(events.Select(value => value.Operation), Is.EqualTo(new[]
        {
            "ACCOUNT.DEACTIVATED", "ACCOUNT.REACTIVATED", "ACCOUNT.DELETED", "ACCOUNT.RESTORED"
        }));
        Assert.That(events.All(value => value.ActorId == administratorId && value.Result == "Succeeded"), Is.True);
        Assert.That(events[0].Reason, Is.EqualTo("temporary suspension"));

        var auditEvent = await db.IdentityAuditEvents.SingleAsync(value => value.EventId == events[0].EventId);
        auditEvent.Reason = "tampered";
        Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
    }

    [Test]
    public async Task UserAdministration_RollsBackAccountChangeWhenAuditInsertFails()
    {
        var tenantId = Guid.NewGuid();
        var administratorId = Guid.NewGuid();
        var targetUserId = Guid.NewGuid();
        var clock = new Mock<IClock>();
        clock.Setup(value => value.UtcNow).Returns(DateTimeOffset.UtcNow);
        var tenant = new TestTenantContext(tenantId);
        var connectionString = CreateIsolatedConnectionString();
        await using var db = CreateContext(tenant, clock.Object, connectionString);
        await db.Database.EnsureDeletedAsync();
        await db.Database.MigrateAsync();

        db.Users.AddRange(
            new AuthUserEntity { UserId = administratorId, Email = $"admin-{Guid.NewGuid():N}@atomic.test", PasswordHash = "hash" },
            new AuthUserEntity { UserId = targetUserId, Email = $"target-{Guid.NewGuid():N}@atomic.test", PasswordHash = "hash" });
        db.TenantMemberships.Add(new AuthTenantMembershipEntity { UserId = administratorId, TenantId = tenantId });
        var manage = await db.Permissions.SingleAsync(value => value.Code == "AUTH.USERS.MANAGE");
        db.BusinessRolePermissions.Add(new AuthBusinessRolePermissionEntity
        {
            RoleId = AuthAdminRoleId, PermissionId = manage.PermissionId, ModuleId = AuthModuleId
        });
        await db.SaveChangesAsync();
        db.RoleAssignments.Add(new AuthRoleAssignmentEntity
        {
            AssignmentId = Guid.NewGuid(), UserId = administratorId, TenantId = tenantId,
            RoleId = AuthAdminRoleId, AssignedByActorId = SystemActorId, AssignedAtUtc = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync();

        await db.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER Auth.TR_RejectIdentityAuditInsert
            ON Auth.IdentityAuditEvents
            AFTER INSERT
            AS
            BEGIN
                THROW 51000, 'intentional audit persistence failure', 1;
            END;
            """);

        var actorContext = new Mock<IAuthActorContext>();
        actorContext.Setup(value => value.ActorId).Returns(administratorId);
        var service = new AuthUserAdministrationService(db, tenant, actorContext.Object,
            new AuthAuthorizationService(db, tenant, clock.Object), clock.Object);

        await Assert.ThrowsAsync<DbUpdateException>(async () => await service.DeleteAsync(targetUserId));

        await using var verification = CreateContext(tenant, clock.Object, connectionString);
        var persisted = await verification.Users.AsNoTracking().SingleAsync(value => value.UserId == targetUserId);
        Assert.That(persisted.IsActive, Is.True);
        Assert.That(persisted.DeletedAtUtc, Is.Null);
        Assert.That(await verification.IdentityAuditEvents.CountAsync(value => value.UserId == targetUserId), Is.Zero);
    }

    private static string CreateIsolatedConnectionString()
        => new SqlConnectionStringBuilder(SqlServerAuthenticationDatabase.ConnectionString)
        {
            InitialCatalog = $"AuthIdentity_{Guid.NewGuid():N}"
        }.ConnectionString;

    private static AuthDbContext CreateContext(TestTenantContext tenant, IClock clock, string connectionString)
        => new(Options.Create(new KukulcanDatabaseOptions
        {
            Provider = DatabaseProvider.SqlServer,
            ConnectionString = connectionString
        }), tenant, clock, new Mock<IDomainEventDispatcher>().Object);

    private sealed class TestTenantContext(Guid tenantId) : KUKULCAN.SharedKernel.Database.Abstractions.ITenantContext
    {
        public Guid TenantId { get; set; } = tenantId;
    }
}
