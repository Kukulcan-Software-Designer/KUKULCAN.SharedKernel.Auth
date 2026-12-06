using System.Data.Common;
using KUKULCAN.SharedKernel.Abstractions;
using KUKULCAN.SharedKernel.Auth.Entities;
using KUKULCAN.SharedKernel.Auth.Persistence;
using KUKULCAN.SharedKernel.Database.Abstractions;
using KUKULCAN.SharedKernel.Database.Configuration;
using KUKULCAN.SharedKernel.DomainEvents.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Moq;
using NUnit.Framework;

namespace KUKULCAN.SharedKernel.Auth.SQLServer.Integration;

[TestFixture]
[NonParallelizable]
public sealed class AuthRbacMigrationLifecycleIntegrationTests
{
    private static readonly Guid SeedModuleId = Guid.Parse("10000000-0000-0000-0000-000000000001");
    private static readonly Guid SeedRoleId = Guid.Parse("20000000-0000-0000-0000-000000000001");
    private static readonly Guid SystemActorId = Guid.Parse("00000000-0000-0000-0000-000000000001");

    [Test]
    public async Task DB018_HistoricalAssignmentsRemainReadableAfterMigrationsAreReapplied()
    {
        var connectionString = CreateUniqueDatabaseConnectionString(SqlServerAuthenticationDatabase.ConnectionString);
        var tenantId = Guid.NewGuid();
        await using var context = CreateContext(connectionString, tenantId);
        await context.Database.MigrateAsync();
        var userId = Guid.NewGuid();
        context.Users.Add(new AuthUserEntity
        {
            UserId = userId,
            Email = $"db018-{userId:N}@test.local",
            PasswordHash = "hash",
            TenantMemberships = [new AuthTenantMembershipEntity { UserId = userId, TenantId = tenantId }]
        });
        await context.SaveChangesAsync();
        var assignmentId = Guid.NewGuid();
        context.RoleAssignments.Add(new AuthRoleAssignmentEntity
        {
            AssignmentId = assignmentId,
            UserId = userId,
            TenantId = tenantId,
            RoleId = SeedRoleId,
            AssignedByActorId = SystemActorId,
            AssignedAtUtc = DateTimeOffset.UtcNow,
            AssignmentReason = "DB-018 historical record"
        });
        await context.SaveChangesAsync();

        await context.Database.MigrateAsync();
        var persisted = await context.RoleAssignments.AsNoTracking().SingleAsync(item => item.AssignmentId == assignmentId);
        Assert.Multiple(() =>
        {
            Assert.That(persisted.UserId, Is.EqualTo(userId));
            Assert.That(persisted.TenantId, Is.EqualTo(tenantId));
            Assert.That(persisted.RoleId, Is.EqualTo(SeedRoleId));
            Assert.That(persisted.AssignedByActorId, Is.EqualTo(SystemActorId));
            Assert.That(persisted.AssignmentReason, Is.EqualTo("DB-018 historical record"));
        });
    }

    [Test]
    public async Task DB019_ExistingUsersReceiveExactlyOneHumanActorDuringUpgrade()
    {
        var connectionString = CreateUniqueDatabaseConnectionString(SqlServerAuthenticationDatabase.ConnectionString);
        await using var context = CreateContext(connectionString);
        await context.Database.MigrateAsync("20261002135500_MoveTablesToAuthSchema");
        var firstUserId = Guid.NewGuid();
        var secondUserId = Guid.NewGuid();
        var firstEmail = $"db019-{firstUserId:N}@test.local";
        var secondEmail = $"db019-{secondUserId:N}@test.local";
        var passwordHash = "legacy-hash";
        await context.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO [Auth].[Users] ([UserId], [Email], [PasswordHash]) VALUES ({firstUserId}, {firstEmail}, {passwordHash});
            """);
        await context.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO [Auth].[Users] ([UserId], [Email], [PasswordHash]) VALUES ({secondUserId}, {secondEmail}, {passwordHash});
            """);
        await context.Database.MigrateAsync();

        var users = await context.Users.AsNoTracking()
            .Where(user => user.UserId == firstUserId || user.UserId == secondUserId)
            .OrderBy(user => user.UserId)
            .ToListAsync();
        var actors = await context.Actors.AsNoTracking()
            .Where(actor => actor.UserId == firstUserId || actor.UserId == secondUserId)
            .OrderBy(actor => actor.UserId)
            .ToListAsync();
        Assert.Multiple(() =>
        {
            Assert.That(users, Has.Count.EqualTo(2));
            Assert.That(users.Select(user => user.Email), Is.EquivalentTo(new[] { firstEmail, secondEmail }));
            Assert.That(users.All(user => user.PasswordHash == passwordHash), Is.True);
            Assert.That(actors, Has.Count.EqualTo(2));
            Assert.That(actors.Select(actor => actor.ActorId), Is.EquivalentTo(new[] { firstUserId, secondUserId }));
            Assert.That(actors.All(actor => actor.ActorType == AuthActorType.Human), Is.True);
            Assert.That(actors.All(actor => actor.UserId == actor.ActorId), Is.True);
        });
    }

    [Test]
    public async Task DB020_UserAndHumanActorAreSavedAtomically()
    {
        var connectionString = CreateUniqueDatabaseConnectionString(SqlServerAuthenticationDatabase.ConnectionString);
        await using var context = CreateContext(connectionString);
        await context.Database.MigrateAsync();
        var userId = Guid.NewGuid();
        context.Users.Add(new AuthUserEntity
        {
            UserId = userId,
            Email = $"db020-{userId:N}@test.local",
            PasswordHash = "hash"
        });
        await context.SaveChangesAsync();
        var actor = await context.Actors.AsNoTracking().SingleAsync(item => item.UserId == userId);
        Assert.That(actor.ActorId, Is.EqualTo(userId));
        Assert.That(actor.ActorType, Is.EqualTo(AuthActorType.Human));

        var rejectedUserId = Guid.NewGuid();
        var conflictingActorCode = $"HUMAN_{rejectedUserId:N}";
        context.Actors.Add(new AuthActorEntity
        {
            ActorId = Guid.NewGuid(),
            ActorType = AuthActorType.Service,
            Code = conflictingActorCode,
            Name = "Conflicting service actor",
            IsActive = true
        });
        await context.SaveChangesAsync();
        context.Users.Add(new AuthUserEntity
        {
            UserId = rejectedUserId,
            Email = $"db020-fail-{rejectedUserId:N}@test.local",
            PasswordHash = "hash"
        });
        await Assert.ThrowsAsync<DbUpdateException>(async () => await context.SaveChangesAsync());

        await using var verification = CreateContext(connectionString);
        Assert.That(await verification.Users.AnyAsync(item => item.UserId == rejectedUserId), Is.False);
        Assert.That(await verification.Actors.AnyAsync(item => item.Code == conflictingActorCode && item.ActorType == AuthActorType.Service), Is.True);
    }

    private static AuthDbContext CreateContext(string connectionString, Guid? tenantId = null)
    {
        var clock = new Mock<IClock>(MockBehavior.Strict);
        clock.SetupGet(item => item.UtcNow).Returns(DateTimeOffset.UtcNow);
        return new AuthDbContext(
            Options.Create(new KukulcanDatabaseOptions { Provider = DatabaseProvider.SqlServer, ConnectionString = connectionString }),
            new TestTenantContext(tenantId ?? Guid.NewGuid()),
            clock.Object,
            new Mock<IDomainEventDispatcher>(MockBehavior.Strict).Object);
    }

    private static string CreateUniqueDatabaseConnectionString(string connectionString)
    {
        var builder = new DbConnectionStringBuilder { ConnectionString = connectionString };
        builder["Initial Catalog"] = $"auth_lifecycle_{Guid.NewGuid():N}";
        return builder.ConnectionString;
    }
    private sealed class TestTenantContext(Guid tenantId) : ITenantContext
    {
        public Guid TenantId { get; } = tenantId;
    }
}
