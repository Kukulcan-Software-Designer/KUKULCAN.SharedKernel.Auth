using KUKULCAN.SharedKernel.Abstractions;
using KUKULCAN.SharedKernel.Auth.Authorization;
using KUKULCAN.SharedKernel.Auth.Entities;
using KUKULCAN.SharedKernel.Auth.Persistence;
using KUKULCAN.SharedKernel.Database.Abstractions;
using KUKULCAN.SharedKernel.Database.Configuration;
using KUKULCAN.SharedKernel.DomainEvents.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.EntityFrameworkCore;
using Moq;
using NUnit.Framework;

namespace KUKULCAN.SharedKernel.Auth.PostgreSQL.Integration;

[TestFixture]
[NonParallelizable]
public sealed class AuthAuthorizationResolutionIntegrationTests
{
    [Test]
    public async Task Authorization_ResolvesCurrentStateAndPropagatesInfrastructureFailures()
    {
        var now = new DateTimeOffset(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var userA = Guid.NewGuid();
        var userB = Guid.NewGuid();
        var noMembershipUser = Guid.NewGuid();
        var suffix = CreateAsciiSuffix();
        var tenantContext = new TestTenantContext(tenantA);
        var clock = new Mock<IClock>(MockBehavior.Strict);
        clock.Setup(value => value.UtcNow).Returns(() => now);

        await using var context = new AuthDbContext(
            Options.Create(new KukulcanDatabaseOptions
            {
                Provider = DatabaseProvider.PostgresSql,
                ConnectionString = PostgreSQLAuthenticationDatabase.ConnectionString
            }),
            tenantContext,
            clock.Object,
            new Mock<IDomainEventDispatcher>().Object);

        await context.Database.EnsureDeletedAsync();
        await context.Database.MigrateAsync();

        context.Users.AddRange(
            new AuthUserEntity { UserId = userA, Email = $"{suffix.ToLowerInvariant()}a@auth-resolution.test", PasswordHash = "test-hash" },
            new AuthUserEntity { UserId = userB, Email = $"{suffix.ToLowerInvariant()}b@auth-resolution.test", PasswordHash = "test-hash" },
            new AuthUserEntity { UserId = noMembershipUser, Email = $"{suffix.ToLowerInvariant()}c@auth-resolution.test", PasswordHash = "test-hash" });
        context.TenantMemberships.AddRange(
            new AuthTenantMembershipEntity { UserId = userA, TenantId = tenantA },
            new AuthTenantMembershipEntity { UserId = userA, TenantId = tenantB },
            new AuthTenantMembershipEntity { UserId = userB, TenantId = tenantB });
        
        var moduleA = new AuthModuleEntity { ModuleId = Guid.NewGuid(), Code = $"RESOLUTION_{suffix}", Name = "Resolution module" };
        var moduleB = new AuthModuleEntity { ModuleId = Guid.NewGuid(), Code = $"OTHER_{suffix}", Name = "Other module" };
        context.Modules.AddRange(moduleA, moduleB);

        var permissionA = new AuthPermissionEntity { PermissionId = Guid.NewGuid(), ModuleId = moduleA.ModuleId, Code = "READ_A", Name = "Read A" };
        var permissionB = new AuthPermissionEntity { PermissionId = Guid.NewGuid(), ModuleId = moduleA.ModuleId, Code = "READ_B", Name = "Read B" };
        var permissionRevoked = new AuthPermissionEntity { PermissionId = Guid.NewGuid(), ModuleId = moduleA.ModuleId, Code = "READ_REVOKED", Name = "Read revoked" };
        var permissionExpired = new AuthPermissionEntity { PermissionId = Guid.NewGuid(), ModuleId = moduleA.ModuleId, Code = "READ_EXPIRED", Name = "Read expired" };
        var permissionOtherModule = new AuthPermissionEntity { PermissionId = Guid.NewGuid(), ModuleId = moduleB.ModuleId, Code = "READ_OTHER", Name = "Read other module" };
        var permissionTimeBound = new AuthPermissionEntity { PermissionId = Guid.NewGuid(), ModuleId = moduleA.ModuleId, Code = "READ_TIMEBOUND", Name = "Read time bound" };
        context.Permissions.AddRange(permissionA, permissionB, permissionRevoked, permissionExpired, permissionOtherModule, permissionTimeBound);

        var roleA = CreateRole(moduleA, $"ROLE_A_{suffix}");
        var roleB = CreateRole(moduleA, $"ROLE_B_{suffix}");
        var roleRevoked = CreateRole(moduleA, $"ROLE_REVOKED_{suffix}");
        var roleExpired = CreateRole(moduleA, $"ROLE_EXPIRED_{suffix}");
        var roleOtherModule = CreateRole(moduleB, $"ROLE_OTHER_{suffix}");
        var roleTimeBound = CreateRole(moduleA, $"ROLE_TIMEBOUND_{suffix}");
        context.BusinessRoles.AddRange(roleA, roleB, roleRevoked, roleExpired, roleOtherModule, roleTimeBound);
        context.BusinessRolePermissions.AddRange(
            Link(roleA, permissionA),
            Link(roleB, permissionB),
            Link(roleRevoked, permissionRevoked),
            Link(roleExpired, permissionExpired),
            Link(roleOtherModule, permissionOtherModule),
            Link(roleTimeBound, permissionTimeBound));

        await context.SaveChangesAsync();

        var systemActorId = Guid.Parse("00000000-0000-0000-0000-000000000001");
        var assignmentA = Assignment(userA, tenantA, roleA, systemActorId, now);
        context.RoleAssignments.AddRange(
            assignmentA,
            Assignment(userA, tenantA, roleB, systemActorId, now),
            Assignment(userA, tenantA, roleRevoked, systemActorId, now, revokedAt: now.AddMinutes(-1)),
            Assignment(userA, tenantA, roleExpired, systemActorId, now, expiresAt: now),
            Assignment(userA, tenantA, roleOtherModule, systemActorId, now),
            Assignment(userB, tenantB, roleA, systemActorId, now),
            Assignment(userA, tenantA, roleTimeBound, systemActorId, now, expiresAt: now.AddMinutes(5)));
        await context.SaveChangesAsync();

        clock.Invocations.Clear();
        var authorization = new AuthAuthorizationService(context, tenantContext, clock.Object);

        Assert.That(await authorization.IsAuthorizedAsync(userA, tenantA, moduleA.Code, permissionA.Code), Is.True,
            "The first role must grant its permission.");
        Assert.That(await authorization.IsAuthorizedAsync(userA, tenantA, moduleA.Code, permissionB.Code), Is.True,
            "The second role must contribute to the union of permissions.");

        // AUT-015: an unknown module must never resolve to an authorization grant.
        Assert.That(await authorization.IsAuthorizedAsync(userA, tenantA, $"UNKNOWN_{suffix}", permissionA.Code), Is.False,
            "An unknown module must deny authorization even when the permission exists in another module.");

        // AUT-016: both an unknown permission and a permission owned by another module must deny.
        Assert.That(await authorization.IsAuthorizedAsync(userA, tenantA, moduleA.Code, "READ_UNKNOWN"), Is.False,
            "No active role grants an unknown permission.");
        Assert.That(await authorization.IsAuthorizedAsync(userA, tenantA, moduleA.Code, permissionRevoked.Code), Is.False,
            "A revoked assignment must not contribute permissions.");
        Assert.That(await authorization.IsAuthorizedAsync(userA, tenantA, moduleA.Code, permissionExpired.Code), Is.False,
            "An assignment at its exact expiration instant must not contribute permissions.");
        Assert.That(await authorization.IsAuthorizedAsync(userA, tenantA, moduleA.Code, permissionOtherModule.Code), Is.False,
            "A role from another module must not contribute permissions.");
        Assert.That(await authorization.IsAuthorizedAsync(noMembershipUser, tenantA, moduleA.Code, permissionA.Code), Is.False,
            "A user without tenant membership must not be authorized.");
        Assert.That(await authorization.IsAuthorizedAsync(userB, tenantA, moduleA.Code, permissionA.Code), Is.False,
            "An assignment in another tenant must not contribute permissions.");

        // AUT-017: an explicit tenant that differs from the authenticated tenant context must fail closed.
        var clockReadsBeforeMismatch = clock.Invocations.Count(invocation => invocation.Method.Name == "get_UtcNow");
        Assert.That(await authorization.IsAuthorizedAsync(userA, tenantB, moduleA.Code, permissionA.Code), Is.False);
        Assert.That(clock.Invocations.Count(invocation => invocation.Method.Name == "get_UtcNow"), Is.EqualTo(clockReadsBeforeMismatch),
            "A tenant-context mismatch must be rejected before temporal evaluation or persistence access.");

        // AUT-018: exactly one UTC clock read per evaluation.
        var clockReadsBeforeEvaluation = clock.Invocations.Count(invocation => invocation.Method.Name == "get_UtcNow");
        Assert.That(await authorization.IsAuthorizedAsync(userA, tenantA, moduleA.Code, permissionA.Code), Is.True);
        Assert.That(clock.Invocations.Count(invocation => invocation.Method.Name == "get_UtcNow"), Is.EqualTo(clockReadsBeforeEvaluation + 1));

        // AUT-019: cancellation is propagated from the EF Core query.
        using (var cancellation = new CancellationTokenSource())
        {
            await cancellation.CancelAsync();
            await Assert.ThrowsAsync<OperationCanceledException>(async () =>
                await authorization.IsAuthorizedAsync(userA, tenantA, moduleA.Code, permissionA.Code, cancellation.Token));
        }

        // AUT-021: revocation between evaluations takes effect immediately without a positive cache.
        Assert.That(await authorization.IsAuthorizedAsync(userA, tenantA, moduleA.Code, permissionA.Code), Is.True);
        assignmentA.RevokedAtUtc = now.AddMinutes(1);
        assignmentA.RevokedByActorId = systemActorId;
        await context.SaveChangesAsync();
        Assert.That(await authorization.IsAuthorizedAsync(userA, tenantA, moduleA.Code, permissionA.Code), Is.False);

        // AUT-022: expiry between evaluations takes effect immediately without a positive cache.
        Assert.That(await authorization.IsAuthorizedAsync(userA, tenantA, moduleA.Code, permissionTimeBound.Code), Is.True);
        now = now.AddMinutes(5);
        Assert.That(await authorization.IsAuthorizedAsync(userA, tenantA, moduleA.Code, permissionTimeBound.Code), Is.False);

        var tenantBContext = new TestTenantContext(tenantB);
        await using var tenantBDbContext = new AuthDbContext(
            Options.Create(new KukulcanDatabaseOptions
            {
                Provider = DatabaseProvider.PostgresSql,
                ConnectionString = PostgreSQLAuthenticationDatabase.ConnectionString
            }),
            tenantBContext,
            clock.Object,
            new Mock<IDomainEventDispatcher>().Object);
        var tenantBAuthorization = new AuthAuthorizationService(tenantBDbContext, tenantBContext, clock.Object);
        Assert.That(await tenantBAuthorization.IsAuthorizedAsync(userB, tenantB, moduleA.Code, permissionA.Code), Is.True,
            "The same role may authorize independently in its own tenant.");

        // AUT-020: infrastructure failures must propagate, never become a positive authorization result.
                var unavailableConnectionString = new Npgsql.NpgsqlConnectionStringBuilder(PostgreSQLAuthenticationDatabase.ConnectionString)
        {
            Host = "127.0.0.1",
            Port = 1,
            Timeout = 1
        }.ConnectionString;
        await using var unavailableContext = new AuthDbContext(
            Options.Create(new KukulcanDatabaseOptions
            {
                Provider = DatabaseProvider.PostgresSql,
                ConnectionString = unavailableConnectionString
            }),
            tenantContext,
            clock.Object,
            new Mock<IDomainEventDispatcher>().Object);
        var unavailableAuthorization = new AuthAuthorizationService(unavailableContext, tenantContext, clock.Object);
        var persistenceException = await NUnit.Framework.Assert.CatchAsync<Exception>(async () =>
            await unavailableAuthorization.IsAuthorizedAsync(userA, tenantA, moduleA.Code, permissionA.Code));
        Assert.That(ContainsDatabaseException(persistenceException), Is.True,
            "The provider's database exception must propagate, even when EF Core wraps it in its retry exception.");
    }

    [TestCase(false, null, true)]
    [TestCase(true, "2026-12-01T00:00:00+00:00", true)]
    [TestCase(true, null, false)]
    public async Task Authorization_DeniesInactiveDeletedOrActorDisabledHumanAccount(
        bool isActive,
        string? deletedAtUtc,
        bool actorIsActive)
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var suffix = CreateAsciiSuffix();
        var now = DateTimeOffset.UtcNow;
        await using var context = new AuthDbContext(
            Options.Create(new KukulcanDatabaseOptions
            {
                Provider = DatabaseProvider.PostgresSql,
                ConnectionString = PostgreSQLAuthenticationDatabase.ConnectionString
            }),
            new TestTenantContext(tenantId),
            new Mock<IClock>().Object,
            new Mock<IDomainEventDispatcher>().Object);

        await context.Database.EnsureDeletedAsync();
        await context.Database.MigrateAsync();

        context.Users.Add(new AuthUserEntity
        {
            UserId = userId,
            Email = $"{suffix.ToLowerInvariant()}@account-state.test",
            PasswordHash = "test-hash",
            IsActive = isActive,
            DeletedAtUtc = deletedAtUtc is null ? null : DateTimeOffset.Parse(deletedAtUtc),
            Actor = new AuthActorEntity
            {
                ActorId = userId,
                UserId = userId,
                ActorType = AuthActorType.Human,
                Code = $"HUMAN_{suffix}",
                IsActive = actorIsActive
            }
        });
        context.TenantMemberships.Add(new AuthTenantMembershipEntity
        {
            UserId = userId,
            TenantId = tenantId
        });

        var module = new AuthModuleEntity
        {
            ModuleId = Guid.NewGuid(),
            Code = $"ACCOUNT_STATE_{suffix}",
            Name = "Account state module"
        };
        var permission = new AuthPermissionEntity
        {
            PermissionId = Guid.NewGuid(),
            ModuleId = module.ModuleId,
            Code = "READ",
            Name = "Read"
        };
        var role = CreateRole(module, $"ACCOUNT_STATE_ROLE_{suffix}");
        context.Modules.Add(module);
        context.Permissions.Add(permission);
        context.BusinessRoles.Add(role);
        context.BusinessRolePermissions.Add(Link(role, permission));
        await context.SaveChangesAsync();

        var systemActorId = Guid.Parse("00000000-0000-0000-0000-000000000001");
        context.RoleAssignments.Add(Assignment(userId, tenantId, role, systemActorId, now));
        await context.SaveChangesAsync();

        var authorization = new AuthAuthorizationService(
            context,
            new TestTenantContext(tenantId),
            new Mock<IClock>().Object);

        Assert.That(
            await authorization.IsAuthorizedAsync(userId, tenantId, module.Code, permission.Code),
            Is.False);
    }

    private static bool ContainsDatabaseException(Exception? exception)
        => exception is System.Data.Common.DbException
            || exception?.InnerException is not null && ContainsDatabaseException(exception.InnerException);

    private static AuthBusinessRoleEntity CreateRole(AuthModuleEntity module, string code)
        => new() { RoleId = Guid.NewGuid(), ModuleId = module.ModuleId, Code = code, Name = code };

    private static AuthBusinessRolePermissionEntity Link(AuthBusinessRoleEntity role, AuthPermissionEntity permission)
        => new() { RoleId = role.RoleId, PermissionId = permission.PermissionId, ModuleId = role.ModuleId };

    private static AuthRoleAssignmentEntity Assignment(
        Guid userId,
        Guid tenantId,
        AuthBusinessRoleEntity role,
        Guid actorId,
        DateTimeOffset assignedAt,
        DateTimeOffset? expiresAt = null,
        DateTimeOffset? revokedAt = null)
        => new()
        {
            AssignmentId = Guid.NewGuid(),
            UserId = userId,
            TenantId = tenantId,
            RoleId = role.RoleId,
            AssignedByActorId = actorId,
            AssignedAtUtc = assignedAt,
            ExpiresAtUtc = expiresAt,
            RevokedAtUtc = revokedAt,
            RevokedByActorId = revokedAt is null ? null : actorId
        };

    private static string CreateAsciiSuffix()
    {
        var value = Guid.NewGuid().ToString("N").ToUpperInvariant();
        return new string(value.Select(character => character is >= '0' and <= '9'
            ? (char)('A' + character - '0')
            : character).ToArray());
    }

    private sealed class TestTenantContext(Guid tenantId) : ITenantContext
    {
        public Guid TenantId { get; set; } = tenantId;
    }
}
