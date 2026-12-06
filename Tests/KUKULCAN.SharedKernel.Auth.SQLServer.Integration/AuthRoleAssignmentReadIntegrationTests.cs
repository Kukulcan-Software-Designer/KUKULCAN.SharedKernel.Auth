using KUKULCAN.SharedKernel.Abstractions;
using KUKULCAN.SharedKernel.Auth.Authorization;
using KUKULCAN.SharedKernel.Auth.Entities;
using KUKULCAN.SharedKernel.Auth.Persistence;
using KUKULCAN.SharedKernel.Database.Abstractions;
using KUKULCAN.SharedKernel.DomainEvents.Abstractions;
using Microsoft.EntityFrameworkCore;
using Moq;
using NUnit.Framework;

namespace KUKULCAN.SharedKernel.Auth.SQLServer.Integration;

[TestFixture]
[NonParallelizable]
public sealed class AuthRoleAssignmentReadIntegrationTests
{
    private static readonly Guid SystemActorId = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private static readonly Guid AuthModuleId = Guid.Parse("10000000-0000-0000-0000-000000000001");
    private static readonly Guid AuthAdminRoleId = Guid.Parse("20000000-0000-0000-0000-000000000001");

    [Test]
    public async Task RoleAssignmentRead_ReturnsCompleteHistoryOnlyForCurrentTenant()
    {
        var now = new DateTimeOffset(DateTimeOffset.UtcNow.Ticks / 10 * 10, TimeSpan.Zero);
        var tenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var serviceActorId = Guid.NewGuid();
        var suffix = new string(Guid.NewGuid().ToByteArray().Take(10).Select(value => (char)('A' + value % 26)).ToArray());
        var tenantContext = new AuthDbContextFactory.TestTenantContext(tenantId);
        await using var context = await AuthDbContextFactory.CreateAsync(SqlServerAuthenticationDatabase.ConnectionString, tenantId);
        await SeedAuthCatalogAsync(context);

        context.Users.Add(new AuthUserEntity
        {
            UserId = userId,
            Email = $"{suffix.ToLowerInvariant()}@assignment-read.test",
            PasswordHash = "integration-test-hash"
        });
        context.TenantMemberships.AddRange(
            new AuthTenantMembershipEntity { UserId = userId, TenantId = tenantId },
            new AuthTenantMembershipEntity { UserId = userId, TenantId = otherTenantId });
        context.Actors.Add(new AuthActorEntity
        {
            ActorId = serviceActorId,
            ActorType = AuthActorType.Service,
            Code = $"READ_SERVICE_{suffix}",
            Name = "Assignment read integration service",
            IsActive = true
        });
        var firstRoleId = Guid.NewGuid();
        var secondRoleId = Guid.NewGuid();
        context.BusinessRoles.AddRange(
            new AuthBusinessRoleEntity { RoleId = firstRoleId, ModuleId = AuthModuleId, Code = $"READ_FIRST_{suffix}", Name = "First historical role" },
            new AuthBusinessRoleEntity { RoleId = secondRoleId, ModuleId = AuthModuleId, Code = $"READ_SECOND_{suffix}", Name = "Second current role" });
        await context.SaveChangesAsync();

        var firstAssignmentId = Guid.NewGuid();
        var secondAssignmentId = Guid.NewGuid();
        var otherTenantAssignmentId = Guid.NewGuid();
        context.RoleAssignments.AddRange(
            new AuthRoleAssignmentEntity { AssignmentId = firstAssignmentId, UserId = userId, TenantId = tenantId, RoleId = firstRoleId, AssignedByActorId = SystemActorId, AssignedAtUtc = now.AddDays(-3) },
            new AuthRoleAssignmentEntity { AssignmentId = secondAssignmentId, UserId = userId, TenantId = tenantId, RoleId = secondRoleId, AssignedByActorId = SystemActorId, AssignedAtUtc = now.AddDays(-2) },
            new AuthRoleAssignmentEntity { AssignmentId = otherTenantAssignmentId, UserId = userId, TenantId = otherTenantId, RoleId = firstRoleId, AssignedByActorId = SystemActorId, AssignedAtUtc = now });
        await context.SaveChangesAsync();

        var firstAssignment = await context.RoleAssignments.SingleAsync(value => value.AssignmentId == firstAssignmentId);
        firstAssignment.RevokedAtUtc = now.AddDays(-1);
        firstAssignment.RevokedByActorId = serviceActorId;
        firstAssignment.RevocationReason = "Historical revocation";
        await context.SaveChangesAsync();

        var actorContext = new Mock<IAuthActorContext>(MockBehavior.Strict);
        actorContext.Setup(value => value.ActorId).Returns(serviceActorId);
        var clock = new Mock<IClock>(MockBehavior.Strict);
        clock.Setup(value => value.UtcNow).Returns(now);
        var authorization = new AuthAuthorizationService(context, tenantContext, clock.Object);
        var service = new AuthRoleAssignmentService(context, tenantContext, clock.Object, actorContext.Object, authorization);

        var entries = await service.GetAssignmentsAsync(userId);

        Assert.That(entries.Select(value => value.AssignmentId), Is.EqualTo(new[] { secondAssignmentId, firstAssignmentId }));
        Assert.That(entries[0].RoleCode, Is.EqualTo($"READ_SECOND_{suffix}"));
        Assert.That(entries[0].ModuleCode, Is.EqualTo("AUTH"));
        Assert.That(entries[0].RevokedAtUtc, Is.Null);
        var persistedRevocationTime = await context.RoleAssignments
            .Where(value => value.AssignmentId == firstAssignmentId)
            .Select(value => value.RevokedAtUtc)
            .SingleAsync();
        Assert.That(entries[1].RevokedAtUtc, Is.EqualTo(persistedRevocationTime));
        Assert.That(entries[1].RevocationReason, Is.EqualTo("Historical revocation"));
        Assert.That(entries.All(value => value.TenantId == tenantId), Is.True);
        Assert.That(entries.Any(value => value.AssignmentId == otherTenantAssignmentId), Is.False);

        await context.Database.EnsureDeletedAsync();
    }

    [Test]
    public async Task RoleAssignmentRead_RequiresReadPermissionForHumanActor()
    {
        var tenantId = Guid.NewGuid();
        var adminUserId = Guid.NewGuid();
        var deniedUserId = Guid.NewGuid();
        var targetUserId = Guid.NewGuid();
        var suffix = new string(Guid.NewGuid().ToByteArray().Take(10).Select(value => (char)('A' + value % 26)).ToArray());
        var tenantContext = new AuthDbContextFactory.TestTenantContext(tenantId);
        await using var context = await AuthDbContextFactory.CreateAsync(SqlServerAuthenticationDatabase.ConnectionString, tenantId);
        await SeedAuthCatalogAsync(context);

        context.Users.AddRange(
            new AuthUserEntity { UserId = adminUserId, Email = $"{suffix.ToLowerInvariant()}-admin@assignment-read.test", PasswordHash = "hash" },
            new AuthUserEntity { UserId = deniedUserId, Email = $"{suffix.ToLowerInvariant()}-denied@assignment-read.test", PasswordHash = "hash" },
            new AuthUserEntity { UserId = targetUserId, Email = $"{suffix.ToLowerInvariant()}-target@assignment-read.test", PasswordHash = "hash" });
        context.TenantMemberships.AddRange(
            new AuthTenantMembershipEntity { UserId = adminUserId, TenantId = tenantId },
            new AuthTenantMembershipEntity { UserId = deniedUserId, TenantId = tenantId },
            new AuthTenantMembershipEntity { UserId = targetUserId, TenantId = tenantId });
        await context.SaveChangesAsync();
        context.RoleAssignments.Add(new AuthRoleAssignmentEntity
        {
            AssignmentId = Guid.NewGuid(),
            UserId = adminUserId,
            TenantId = tenantId,
            RoleId = AuthAdminRoleId,
            AssignedByActorId = SystemActorId,
            AssignedAtUtc = DateTimeOffset.UtcNow
        });
        await context.SaveChangesAsync();

        var clock = new Mock<IClock>(MockBehavior.Strict);
        clock.Setup(value => value.UtcNow).Returns(DateTimeOffset.UtcNow);
        var authorization = new AuthAuthorizationService(context, tenantContext, clock.Object);
        var adminActorContext = new Mock<IAuthActorContext>(MockBehavior.Strict);
        adminActorContext.Setup(value => value.ActorId).Returns(adminUserId);
        var adminService = new AuthRoleAssignmentService(context, tenantContext, clock.Object, adminActorContext.Object, authorization);
        Assert.That(await adminService.GetAssignmentsAsync(targetUserId), Is.Empty);

        var deniedActorContext = new Mock<IAuthActorContext>(MockBehavior.Strict);
        deniedActorContext.Setup(value => value.ActorId).Returns(deniedUserId);
        var deniedService = new AuthRoleAssignmentService(context, tenantContext, clock.Object, deniedActorContext.Object, authorization);
        await Assert.ThrowsAsync<AuthAuthorizationDeniedException>(async () => await deniedService.GetAssignmentsAsync(targetUserId));

        await context.Database.EnsureDeletedAsync();
    }

    private static async Task SeedAuthCatalogAsync(AuthDbContext context)
    {
        var readPermissionId = Guid.Parse("30000000-0000-0000-0000-000000000004");
        context.Actors.Add(new AuthActorEntity
        {
            ActorId = SystemActorId,
            ActorType = AuthActorType.System,
            Code = "AUTH.SYSTEM",
            Name = "Auth system actor",
            IsActive = true
        });
        context.Modules.Add(new AuthModuleEntity { ModuleId = AuthModuleId, Code = "AUTH", Name = "Authorization" });
        context.Permissions.Add(new AuthPermissionEntity
        {
            PermissionId = readPermissionId,
            ModuleId = AuthModuleId,
            Code = "AUTH.ROLE_ASSIGNMENT.READ",
            Name = "Read role assignments"
        });
        context.BusinessRoles.Add(new AuthBusinessRoleEntity
        {
            RoleId = AuthAdminRoleId,
            ModuleId = AuthModuleId,
            Code = "AUTH.ADMIN",
            Name = "Authorization administrator"
        });
        context.BusinessRolePermissions.Add(new AuthBusinessRolePermissionEntity
        {
            RoleId = AuthAdminRoleId,
            PermissionId = readPermissionId,
            ModuleId = AuthModuleId
        });
        await context.SaveChangesAsync();
    }
}
