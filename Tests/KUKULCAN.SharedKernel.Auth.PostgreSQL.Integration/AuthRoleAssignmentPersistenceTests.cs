using KUKULCAN.SharedKernel.Abstractions;
using KUKULCAN.SharedKernel.Auth.Authorization;
using KUKULCAN.SharedKernel.Auth.Entities;
using KUKULCAN.SharedKernel.Auth.Persistence;
using KUKULCAN.SharedKernel.Database.Abstractions;
using KUKULCAN.SharedKernel.Database.Configuration;
using KUKULCAN.SharedKernel.DomainEvents.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using Moq;
using NUnit.Framework;

namespace KUKULCAN.SharedKernel.Auth.PostgreSQL.Integration;

[TestFixture]
[NonParallelizable]
public sealed class AuthRoleAssignmentPersistenceTests
{
    private static readonly Guid SystemActorId =
        Guid.Parse("00000000-0000-0000-0000-000000000001");

    [Test]
    public async Task RoleAssignment_EnforcesActiveUniquenessAndPermanentHistory()
    {
        var connection = PostgreSQLAuthenticationDatabase.ConnectionString;

        var now = DateTimeOffset.UtcNow;
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var roleId = Guid.NewGuid();
        var moduleId = Guid.NewGuid();
        var suffix = CreateAsciiSuffix();
        var moduleCode = $"RBAC_{suffix}";
        var permissionCode = $"{moduleCode}.READ";
        var roleCode = $"{moduleCode}_READER";
        var assignmentId = Guid.NewGuid();

        var clock = new Mock<IClock>(MockBehavior.Strict);
        clock.Setup(value => value.UtcNow).Returns(now);

        await using var context = new AuthDbContext(
            Options.Create(new KukulcanDatabaseOptions
            {
                Provider = DatabaseProvider.PostgresSql,
                ConnectionString = connection
            }),
            new TestTenantContext(tenantId),
            clock.Object,
            new Mock<IDomainEventDispatcher>().Object);

        await context.Database.EnsureDeletedAsync();
        await context.Database.MigrateAsync();

        context.Users.Add(new AuthUserEntity
        {
            UserId = userId,
            Email = $"{suffix.ToLowerInvariant()}@example.test",
            PasswordHash = "integration-test-hash"
        });
        context.TenantMemberships.Add(new AuthTenantMembershipEntity
        {
            UserId = userId,
            TenantId = tenantId
        });
        context.Modules.Add(new AuthModuleEntity
        {
            ModuleId = moduleId,
            Code = moduleCode,
            Name = "RBAC integration module"
        });
        context.Permissions.Add(new AuthPermissionEntity
        {
            PermissionId = Guid.NewGuid(),
            ModuleId = moduleId,
            Code = permissionCode,
            Name = "Read"
        });
        context.BusinessRoles.Add(new AuthBusinessRoleEntity
        {
            RoleId = roleId,
            ModuleId = moduleId,
            Code = roleCode,
            Name = "Reader"
        });
        context.BusinessRolePermissions.Add(new AuthBusinessRolePermissionEntity
        {
            RoleId = roleId,
            PermissionId = context.Permissions.Local.Single().PermissionId,
            ModuleId = moduleId
        });

        await context.SaveChangesAsync();

        context.RoleAssignments.Add(new AuthRoleAssignmentEntity
        {
            AssignmentId = assignmentId,
            UserId = userId,
            TenantId = tenantId,
            RoleId = roleId,
            AssignedByActorId = SystemActorId,
            AssignedAtUtc = now.AddDays(-2),
            ExpiresAtUtc = now.AddMinutes(-1)
        });
        await context.SaveChangesAsync();

        await context.Database.OpenConnectionAsync();
        await using (var command = context.Database.GetDbConnection().CreateCommand())
        {
            command.CommandText = "UPDATE \"Auth\".\"RoleAssignments\" SET \"AssignmentReason\" = 'tampered' WHERE \"AssignmentId\" = @assignmentId";
            var parameter = command.CreateParameter();
            parameter.ParameterName = "assignmentId";
            parameter.Value = assignmentId;
            command.Parameters.Add(parameter);
            await Assert.ThrowsAsync<PostgresException>(async () => await command.ExecuteNonQueryAsync());
        }
        await context.Database.CloseConnectionAsync();

        var authorization = new AuthAuthorizationService(
            context,
            new TestTenantContext(tenantId),
            clock.Object);

        Assert.That(
            await authorization.IsAuthorizedAsync(userId, tenantId, moduleCode, permissionCode),
            Is.False,
            "An expired assignment must not authorize.");

        context.RoleAssignments.Add(new AuthRoleAssignmentEntity
        {
            AssignmentId = Guid.NewGuid(),
            UserId = userId,
            TenantId = tenantId,
            RoleId = roleId,
            AssignedByActorId = SystemActorId,
            AssignedAtUtc = now
        });

        await Assert.ThrowsAsync<DbUpdateException>(async () => await context.SaveChangesAsync());
        context.ChangeTracker.Clear();

        var originalAssignment = await context.RoleAssignments
            .SingleAsync(assignment => assignment.AssignmentId == assignmentId);
        originalAssignment.RevokedAtUtc = now;
        originalAssignment.RevokedByActorId = SystemActorId;
        originalAssignment.RevocationReason = "Explicit regrant";
        await context.SaveChangesAsync();

        await context.Database.OpenConnectionAsync();
        await using (var command = context.Database.GetDbConnection().CreateCommand())
        {
            command.CommandText = "UPDATE \"Auth\".\"RoleAssignments\" SET \"RevocationReason\" = 'tampered' WHERE \"AssignmentId\" = @assignmentId";
            var parameter = command.CreateParameter();
            parameter.ParameterName = "assignmentId";
            parameter.Value = assignmentId;
            command.Parameters.Add(parameter);
            await Assert.ThrowsAsync<PostgresException>(async () => await command.ExecuteNonQueryAsync());
        }
        await context.Database.CloseConnectionAsync();

        var replacementAssignmentId = Guid.NewGuid();
        context.RoleAssignments.Add(new AuthRoleAssignmentEntity
        {
            AssignmentId = replacementAssignmentId,
            UserId = userId,
            TenantId = tenantId,
            RoleId = roleId,
            AssignedByActorId = SystemActorId,
            AssignedAtUtc = now.AddSeconds(1)
        });
        await context.SaveChangesAsync();

        Assert.That(
            await authorization.IsAuthorizedAsync(userId, tenantId, moduleCode, permissionCode),
            Is.True,
            "A new non-expired assignment after explicit revocation must authorize.");

        await context.Database.OpenConnectionAsync();
        await using (var command = context.Database.GetDbConnection().CreateCommand())
        {
            command.CommandText = "DELETE FROM \"Auth\".\"RoleAssignments\" WHERE \"AssignmentId\" = @assignmentId";
            var parameter = command.CreateParameter();
            parameter.ParameterName = "assignmentId";
            parameter.Value = assignmentId;
            command.Parameters.Add(parameter);

            await Assert.ThrowsAsync<PostgresException>(async () => await command.ExecuteNonQueryAsync());
        }
        await context.Database.CloseConnectionAsync();

        Assert.That(
            await context.RoleAssignments.CountAsync(assignment =>
                assignment.UserId == userId &&
                assignment.TenantId == tenantId &&
                assignment.RoleId == roleId),
            Is.EqualTo(2));

        await context.Database.EnsureDeletedAsync();
    }

    [Test]
    public async Task RoleAssignmentService_RecordsTrustedServiceActorAndRevokesLogically()
    {
        var now = DateTimeOffset.UtcNow;
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var serviceActorId = Guid.NewGuid();
        var suffix = CreateAsciiSuffix();
        var clock = new Mock<IClock>(MockBehavior.Strict);
        clock.Setup(value => value.UtcNow).Returns(now);

        await using var context = new AuthDbContext(
            Options.Create(new KukulcanDatabaseOptions
            {
                Provider = DatabaseProvider.PostgresSql,
                ConnectionString = PostgreSQLAuthenticationDatabase.ConnectionString
            }),
            new TestTenantContext(tenantId),
            clock.Object,
            new Mock<IDomainEventDispatcher>().Object);

        await context.Database.EnsureDeletedAsync();
        await context.Database.MigrateAsync();

        context.Users.Add(new AuthUserEntity
        {
            UserId = userId,
            Email = $"{suffix.ToLowerInvariant()}@example.test",
            PasswordHash = "integration-test-hash"
        });
        context.TenantMemberships.Add(new AuthTenantMembershipEntity
        {
            UserId = userId,
            TenantId = tenantId
        });
        context.Actors.Add(new AuthActorEntity
        {
            ActorId = serviceActorId,
            ActorType = AuthActorType.Service,
            Code = $"TEST.SERVICE_{suffix}",
            Name = "Integration test service",
            IsActive = true
        });
        await context.SaveChangesAsync();

        var actorContext = new Mock<IAuthActorContext>(MockBehavior.Strict);
        actorContext.Setup(value => value.ActorId).Returns(serviceActorId);
        var authorization = new AuthAuthorizationService(
            context,
            new TestTenantContext(tenantId),
            clock.Object);
        var assignmentService = new AuthRoleAssignmentService(
            context,
            new TestTenantContext(tenantId),
            clock.Object,
            actorContext.Object,
            authorization);

        var assignmentId = await assignmentService.AssignRoleAsync(
            userId,
            tenantId,
            Guid.Parse("20000000-0000-0000-0000-000000000001"),
            reason: "Bootstrap administrator assignment");

        var assignment = await context.RoleAssignments.SingleAsync(
            value => value.AssignmentId == assignmentId);
        Assert.That(assignment.AssignedByActorId, Is.EqualTo(serviceActorId));
        Assert.That(assignment.AssignedAtUtc.Offset, Is.EqualTo(TimeSpan.Zero));
        Assert.That(assignment.AssignmentReason, Is.EqualTo("Bootstrap administrator assignment"));
        Assert.That(assignment.ExpiresAtUtc, Is.Null);

        await assignmentService.RevokeRoleAsync(assignmentId, "Bootstrap completed");

        var revokedAssignment = await context.RoleAssignments.SingleAsync(
            value => value.AssignmentId == assignmentId);
        Assert.That(revokedAssignment.RevokedByActorId, Is.EqualTo(serviceActorId));
        Assert.That(revokedAssignment.RevokedAtUtc?.Offset, Is.EqualTo(TimeSpan.Zero));
        Assert.That(revokedAssignment.RevocationReason, Is.EqualTo("Bootstrap completed"));

        await Assert.ThrowsAsync<AuthRoleAssignmentAlreadyRevokedException>(async () =>
            await assignmentService.RevokeRoleAsync(assignmentId));

        await context.Database.EnsureDeletedAsync();
    }

    [Test]
    public async Task RoleAssignment_ConcurrentDuplicateInsertionsAllowExactlyOneCommit()
    {
        var connection = PostgreSQLAuthenticationDatabase.ConnectionString;
        var now = DateTimeOffset.UtcNow;
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var roleId = Guid.NewGuid();
        var moduleId = Guid.NewGuid();
        var suffix = CreateAsciiSuffix();
        var clock = new Mock<IClock>(MockBehavior.Strict);
        clock.Setup(value => value.UtcNow).Returns(now);
        var options = Options.Create(new KukulcanDatabaseOptions
        {
            Provider = DatabaseProvider.PostgresSql,
            ConnectionString = connection
        });
        var dispatcher = new Mock<IDomainEventDispatcher>().Object;

        await using (var setupContext = new AuthDbContext(
            options,
            new TestTenantContext(tenantId),
            clock.Object,
            dispatcher))
        {
        await setupContext.Database.EnsureDeletedAsync();
        await setupContext.Database.MigrateAsync();
            setupContext.Users.Add(new AuthUserEntity
            {
                UserId = userId,
                Email = $"{suffix.ToLowerInvariant()}@example.test",
                PasswordHash = "integration-test-hash"
            });
            setupContext.TenantMemberships.Add(new AuthTenantMembershipEntity
            {
                UserId = userId,
                TenantId = tenantId
            });
            setupContext.Modules.Add(new AuthModuleEntity
            {
                ModuleId = moduleId,
                Code = $"RBAC_{suffix}",
                Name = "Concurrent assignment module"
            });
            setupContext.BusinessRoles.Add(new AuthBusinessRoleEntity
            {
                RoleId = roleId,
                ModuleId = moduleId,
                Code = $"RBAC_{suffix}_READER",
                Name = "Reader"
            });
            await setupContext.SaveChangesAsync();
        }

        await using var firstContext = new AuthDbContext(
            options,
            new TestTenantContext(tenantId),
            clock.Object,
            dispatcher);
        await using var secondContext = new AuthDbContext(
            options,
            new TestTenantContext(tenantId),
            clock.Object,
            dispatcher);

        var startGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<bool> TryInsertAsync(AuthDbContext dbContext)
        {
            dbContext.RoleAssignments.Add(new AuthRoleAssignmentEntity
            {
                AssignmentId = Guid.NewGuid(),
                UserId = userId,
                TenantId = tenantId,
                RoleId = roleId,
                AssignedByActorId = SystemActorId,
                AssignedAtUtc = now
            });

            await startGate.Task;
            try
            {
                await dbContext.SaveChangesAsync();
                return true;
            }
            catch (DbUpdateException)
            {
                return false;
            }
        }

        var firstInsert = TryInsertAsync(firstContext);
        var secondInsert = TryInsertAsync(secondContext);
        startGate.SetResult();
        var outcomes = await Task.WhenAll(firstInsert, secondInsert);

        Assert.That(outcomes.Count(value => value), Is.EqualTo(1),
            "The database unique constraint must allow exactly one concurrent grant.");
        Assert.That(outcomes.Count(value => !value), Is.EqualTo(1),
            "The competing grant must fail with a persistence uniqueness violation.");

        await using var verificationContext = new AuthDbContext(
            options,
            new TestTenantContext(tenantId),
            clock.Object,
            dispatcher);
        Assert.That(await verificationContext.RoleAssignments.CountAsync(value =>
            value.UserId == userId && value.TenantId == tenantId && value.RoleId == roleId), Is.EqualTo(1));

        await verificationContext.Database.EnsureDeletedAsync();
    }

    private static string CreateAsciiSuffix()
    {
        var value = Guid.NewGuid().ToString("N").ToUpperInvariant();
        return new string(value.Select(character =>
            character is >= '0' and <= '9'
                ? (char)('A' + character - '0')
                : character).ToArray());
    }

    private sealed class TestTenantContext(Guid tenantId) : ITenantContext
    {
        public Guid TenantId { get; } = tenantId;
    }
}
