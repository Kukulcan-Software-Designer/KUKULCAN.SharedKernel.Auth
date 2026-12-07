using System.Data.Common;
using KUKULCAN.SharedKernel.Abstractions;
using KUKULCAN.SharedKernel.Auth.Authentication.Federated;
using KUKULCAN.SharedKernel.Auth.Authorization;
using KUKULCAN.SharedKernel.Auth.Entities;
using KUKULCAN.SharedKernel.Auth.Persistence;
using KUKULCAN.SharedKernel.Results;
using Microsoft.EntityFrameworkCore;
using Moq;
using NUnit.Framework;

namespace KUKULCAN.SharedKernel.Auth.PostgreSQL.Integration;

[TestFixture]
[NonParallelizable]
public sealed class FederatedIdentityManagementIntegrationTests
{
    [Test]
    public async Task LinkUnlinkAndRelink_RetainsOwnershipAndCreatesIndependentLinkIdentifiers()
    {
        var userId = Guid.NewGuid();
        var subject = $"subject-{Guid.NewGuid():N}";
        var tenantId = Guid.NewGuid();
        var now = new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);
        var clock = new Mock<IClock>(MockBehavior.Strict);
        clock.Setup(value => value.UtcNow).Returns(() => now);
        var actorContext = new Mock<IAuthActorContext>(MockBehavior.Strict);
        actorContext.Setup(value => value.ActorId).Returns(() => userId);

        await using var db = await AuthDbContextFactory.CreateAsync(
            PostgreSQLAuthenticationDatabase.ConnectionString, activeTenantId: tenantId);
        db.Users.Add(new AuthUserEntity
        {
            UserId = userId,
            Email = $"federated-link-{Guid.NewGuid():N}@identity.test",
            PasswordHash = "local-password-hash"
        });
        await db.SaveChangesAsync();

        var provider = new StubFederatedAuthenticationProvider("Google", subject);
        var service = new AuthFederatedIdentityManagementService(db, [provider], actorContext.Object, clock.Object);

        var firstLinkId = await service.LinkAsync(new FederatedAuthenticationRequest("Google", "valid-credential"));
        now = now.AddMinutes(1);
        await service.UnlinkAsync(firstLinkId);
        var federatedStore = new FederatedUserStore(db);
        Assert.That(await federatedStore.FindByFederatedIdentityAsync("Google", subject), Is.Null,
            "an unlinked identity must not authenticate even though permanent ownership remains");
        now = now.AddMinutes(1);
        var secondLinkId = await service.LinkAsync(new FederatedAuthenticationRequest("Google", "valid-credential"));
        Assert.That(await federatedStore.FindByFederatedIdentityAsync("Google", subject), Is.Not.Null);

        Assert.That(secondLinkId, Is.Not.EqualTo(firstLinkId));
        var owner = await db.FederatedIdentities.AsNoTracking()
            .SingleAsync(value => value.Provider == "Google" && value.Subject == subject);
        Assert.That(owner.UserId, Is.EqualTo(userId));

        var history = await db.FederatedIdentityLinks.AsNoTracking()
            .Where(value => value.Provider == "Google" && value.Subject == subject)
            .OrderBy(value => value.LinkedAtUtc)
            .ToListAsync();
        Assert.That(history, Has.Count.EqualTo(2));
        Assert.That(history.Select(value => value.LinkId), Is.EquivalentTo(new[] { firstLinkId, secondLinkId }));
        Assert.That(history[0].UnlinkedAtUtc, Is.EqualTo(new DateTimeOffset(2026, 12, 7, 12, 1, 0, TimeSpan.Zero)));
        Assert.That(history[1].UnlinkedAtUtc, Is.Null);

        var events = await db.IdentityAuditEvents.AsNoTracking()
            .Where(value => value.UserId == userId)
            .OrderBy(value => value.OccurredAtUtc)
            .ToListAsync();
        Assert.That(events.Select(value => value.Operation), Is.EqualTo(new[]
        {
            "FEDERATED.IDENTITY.LINKED", "FEDERATED.IDENTITY.UNLINKED", "FEDERATED.IDENTITY.LINKED"
        }));
        Assert.That(events.All(value => value.Result == "Succeeded" && value.ActorId == userId), Is.True);
        Assert.That(events[0].CorrelationId, Is.EqualTo(firstLinkId));
        Assert.That(events[1].CorrelationId, Is.EqualTo(firstLinkId));
        Assert.That(events[2].CorrelationId, Is.EqualTo(secondLinkId));
    }

    [Test]
    public async Task LinkAsync_AfterUnlink_CannotTransferPermanentOwnershipToAnotherUser()
    {
        var firstUserId = Guid.NewGuid();
        var secondUserId = Guid.NewGuid();
        var subject = $"transfer-{Guid.NewGuid():N}";
        var actorId = firstUserId;
        var clock = new Mock<IClock>();
        clock.Setup(value => value.UtcNow).Returns(DateTimeOffset.UtcNow);
        var actorContext = new Mock<IAuthActorContext>();
        actorContext.Setup(value => value.ActorId).Returns(() => actorId);

        await using var db = await AuthDbContextFactory.CreateAsync(
            PostgreSQLAuthenticationDatabase.ConnectionString, activeTenantId: Guid.NewGuid());
        db.Users.AddRange(
            new AuthUserEntity { UserId = firstUserId, Email = $"owner-{Guid.NewGuid():N}@identity.test", PasswordHash = "hash" },
            new AuthUserEntity { UserId = secondUserId, Email = $"other-{Guid.NewGuid():N}@identity.test", PasswordHash = "hash" });
        await db.SaveChangesAsync();

        var provider = new StubFederatedAuthenticationProvider("Microsoft", subject);
        var service = new AuthFederatedIdentityManagementService(db, [provider], actorContext.Object, clock.Object);
        var linkId = await service.LinkAsync(new FederatedAuthenticationRequest("Microsoft", "valid-credential"));
        await service.UnlinkAsync(linkId);

        actorId = secondUserId;
        await Assert.ThrowsAsync<AuthFederatedIdentityConflictException>(async () =>
            await service.LinkAsync(new FederatedAuthenticationRequest("Microsoft", "valid-credential")));

        db.ChangeTracker.Clear();
        var owner = await db.FederatedIdentities.AsNoTracking()
            .SingleAsync(value => value.Provider == "Microsoft" && value.Subject == subject);
        Assert.That(owner.UserId, Is.EqualTo(firstUserId));
        Assert.That(await db.FederatedIdentityLinks.CountAsync(value => value.Provider == "Microsoft" && value.Subject == subject), Is.EqualTo(1));
        var rejected = await db.IdentityAuditEvents.AsNoTracking()
            .SingleAsync(value => value.UserId == secondUserId && value.Result == "Rejected");
        Assert.That(rejected.Operation, Is.EqualTo("FEDERATED.IDENTITY.LINKED"));
        Assert.That(rejected.Reason, Is.EqualTo(nameof(AuthFederatedIdentityConflictException)));
    }

    [Test]
    public async Task UnlinkAsync_DoesNotRemoveTheLastAuthenticationMethodFromFederatedOnlyAccount()
    {
        var userId = Guid.NewGuid();
        var subject = $"last-method-{Guid.NewGuid():N}";
        var clock = new Mock<IClock>();
        clock.Setup(value => value.UtcNow).Returns(DateTimeOffset.UtcNow);
        var actorContext = new Mock<IAuthActorContext>();
        actorContext.Setup(value => value.ActorId).Returns(userId);

        await using var db = await AuthDbContextFactory.CreateAsync(
            PostgreSQLAuthenticationDatabase.ConnectionString, activeTenantId: Guid.NewGuid());
        db.Users.Add(new AuthUserEntity
        {
            UserId = userId,
            Email = $"federated-only-{Guid.NewGuid():N}@identity.test",
            PasswordHash = null
        });
        await db.SaveChangesAsync();

        var provider = new StubFederatedAuthenticationProvider("Apple", subject);
        var service = new AuthFederatedIdentityManagementService(db, [provider], actorContext.Object, clock.Object);
        var linkId = await service.LinkAsync(new FederatedAuthenticationRequest("Apple", "valid-credential"));

        await Assert.ThrowsAsync<AuthFederatedIdentityLastAuthenticationMethodException>(async () =>
            await service.UnlinkAsync(linkId));

        db.ChangeTracker.Clear();
        var link = await db.FederatedIdentityLinks.AsNoTracking().SingleAsync(value => value.LinkId == linkId);
        Assert.That(link.UnlinkedAtUtc, Is.Null);
        var rejected = await db.IdentityAuditEvents.AsNoTracking()
            .SingleAsync(value => value.UserId == userId && value.Result == "Rejected");
        Assert.That(rejected.Operation, Is.EqualTo("FEDERATED.IDENTITY.UNLINKED"));
        Assert.That(rejected.Reason, Is.EqualTo(nameof(AuthFederatedIdentityLastAuthenticationMethodException)));
    }

    [Test]
    public async Task LinkAsync_ConcurrentAttemptsForSameExternalIdentityProduceOneOwnerAndOneActiveLink()
    {
        var firstUserId = Guid.NewGuid();
        var secondUserId = Guid.NewGuid();
        var subject = $"concurrent-{Guid.NewGuid():N}";
        await using var firstDb = await AuthDbContextFactory.CreateAsync(
            PostgreSQLAuthenticationDatabase.ConnectionString, activeTenantId: Guid.NewGuid());
        firstDb.Users.AddRange(
            new AuthUserEntity { UserId = firstUserId, Email = $"first-{Guid.NewGuid():N}@identity.test", PasswordHash = "hash" },
            new AuthUserEntity { UserId = secondUserId, Email = $"second-{Guid.NewGuid():N}@identity.test", PasswordHash = "hash" });
        await firstDb.SaveChangesAsync();
        await using var secondDb = AuthDbContextFactory.CreateExisting(
            PostgreSQLAuthenticationDatabase.ConnectionString, activeTenantId: Guid.NewGuid());

        var firstActor = new Mock<IAuthActorContext>();
        firstActor.Setup(value => value.ActorId).Returns(firstUserId);
        var secondActor = new Mock<IAuthActorContext>();
        secondActor.Setup(value => value.ActorId).Returns(secondUserId);
        var clock = new Mock<IClock>();
        clock.Setup(value => value.UtcNow).Returns(DateTimeOffset.UtcNow);
        var firstProvider = new StubFederatedAuthenticationProvider("Google", subject);
        var secondProvider = new StubFederatedAuthenticationProvider("Google", subject);
        var firstService = new AuthFederatedIdentityManagementService(firstDb, [firstProvider], firstActor.Object, clock.Object);
        var secondService = new AuthFederatedIdentityManagementService(secondDb, [secondProvider], secondActor.Object, clock.Object);

        var outcomes = await Task.WhenAll(TryLinkAsync(firstService), TryLinkAsync(secondService));

        Assert.That(outcomes.Count(value => value), Is.EqualTo(1));
        firstDb.ChangeTracker.Clear();
        var owner = await firstDb.FederatedIdentities.AsNoTracking()
            .SingleAsync(value => value.Provider == "Google" && value.Subject == subject);
        Assert.That(owner.UserId, Is.AnyOf(firstUserId, secondUserId));
        Assert.That(await firstDb.FederatedIdentityLinks.CountAsync(value => value.Provider == "Google"
            && value.Subject == subject && value.UnlinkedAtUtc == null), Is.EqualTo(1));
        Assert.That(await firstDb.IdentityAuditEvents.CountAsync(value => value.Operation == "FEDERATED.IDENTITY.LINKED"
            && value.Result == "Succeeded"), Is.EqualTo(1));
        Assert.That(await firstDb.IdentityAuditEvents.CountAsync(value => value.Operation == "FEDERATED.IDENTITY.LINKED"
            && value.Result == "Rejected"), Is.EqualTo(1));
    }

    [Test]
    public async Task FederatedIdentityOwnership_CannotBeReassignedOrDeleted()
    {
        var userId = Guid.NewGuid();
        var subject = $"immutable-owner-{Guid.NewGuid():N}";
        var clock = new Mock<IClock>();
        clock.Setup(value => value.UtcNow).Returns(DateTimeOffset.UtcNow);
        var actorContext = new Mock<IAuthActorContext>();
        actorContext.Setup(value => value.ActorId).Returns(userId);
        await using var db = await AuthDbContextFactory.CreateAsync(
            PostgreSQLAuthenticationDatabase.ConnectionString, activeTenantId: Guid.NewGuid());
        db.Users.Add(new AuthUserEntity
        {
            UserId = userId, Email = $"immutable-{Guid.NewGuid():N}@identity.test", PasswordHash = "hash"
        });
        await db.SaveChangesAsync();
        var service = new AuthFederatedIdentityManagementService(db,
            [new StubFederatedAuthenticationProvider("Google", subject)], actorContext.Object, clock.Object);
        await service.LinkAsync(new FederatedAuthenticationRequest("Google", "valid-credential"));

        var owner = await db.FederatedIdentities.SingleAsync(value => value.Provider == "Google" && value.Subject == subject);
        owner.UserId = Guid.NewGuid();
        Assert.Throws<InvalidOperationException>(() => db.SaveChanges());

        db.ChangeTracker.Clear();
        owner = await db.FederatedIdentities.SingleAsync(value => value.Provider == "Google" && value.Subject == subject);
        Assert.That(owner.UserId, Is.EqualTo(userId));
        db.FederatedIdentities.Remove(owner);
        Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
    }

    [Test]
    public async Task FederatedIdentityLinkHistory_CannotBeReopenedOrDeleted()
    {
        var userId = Guid.NewGuid();
        var subject = $"immutable-link-{Guid.NewGuid():N}";
        var clock = new Mock<IClock>();
        clock.Setup(value => value.UtcNow).Returns(DateTimeOffset.UtcNow);
        var actorContext = new Mock<IAuthActorContext>();
        actorContext.Setup(value => value.ActorId).Returns(userId);
        await using var db = await AuthDbContextFactory.CreateAsync(
            PostgreSQLAuthenticationDatabase.ConnectionString, activeTenantId: Guid.NewGuid());
        db.Users.Add(new AuthUserEntity
        {
            UserId = userId, Email = $"immutable-link-{Guid.NewGuid():N}@identity.test", PasswordHash = "hash"
        });
        await db.SaveChangesAsync();
        var service = new AuthFederatedIdentityManagementService(db,
            [new StubFederatedAuthenticationProvider("Google", subject)], actorContext.Object, clock.Object);
        var linkId = await service.LinkAsync(new FederatedAuthenticationRequest("Google", "valid-credential"));
        await service.UnlinkAsync(linkId);

        var link = await db.FederatedIdentityLinks.SingleAsync(value => value.LinkId == linkId);
        link.UnlinkedAtUtc = null;
        Assert.Throws<InvalidOperationException>(() => db.SaveChanges());

        db.ChangeTracker.Clear();
        link = await db.FederatedIdentityLinks.SingleAsync(value => value.LinkId == linkId);
        db.FederatedIdentityLinks.Remove(link);
        Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
    }

    [Test]
    public async Task UnlinkAsync_ConcurrentRemovalsCannotRemoveEveryAuthenticationMethod()
    {
        var userId = Guid.NewGuid();
        await using var firstDb = await AuthDbContextFactory.CreateAsync(
            PostgreSQLAuthenticationDatabase.ConnectionString, activeTenantId: Guid.NewGuid());
        firstDb.Users.Add(new AuthUserEntity
        {
            UserId = userId, Email = $"concurrent-unlink-{Guid.NewGuid():N}@identity.test", PasswordHash = null
        });
        await firstDb.SaveChangesAsync();
        await using var secondDb = AuthDbContextFactory.CreateExisting(
            PostgreSQLAuthenticationDatabase.ConnectionString, activeTenantId: Guid.NewGuid());

        var actor1 = new Mock<IAuthActorContext>();
        actor1.Setup(value => value.ActorId).Returns(userId);
        var actor2 = new Mock<IAuthActorContext>();
        actor2.Setup(value => value.ActorId).Returns(userId);
        var clock = new Mock<IClock>();
        clock.Setup(value => value.UtcNow).Returns(DateTimeOffset.UtcNow);
        var providers = new IFederatedAuthenticationProvider[]
        {
            new StubFederatedAuthenticationProvider("Google", $"google-{Guid.NewGuid():N}"),
            new StubFederatedAuthenticationProvider("Apple", $"apple-{Guid.NewGuid():N}")
        };
        var firstService = new AuthFederatedIdentityManagementService(firstDb, providers, actor1.Object, clock.Object);
        var secondService = new AuthFederatedIdentityManagementService(secondDb, providers, actor2.Object, clock.Object);
        var googleLinkId = await firstService.LinkAsync(new FederatedAuthenticationRequest("Google", "valid"));
        var appleLinkId = await firstService.LinkAsync(new FederatedAuthenticationRequest("Apple", "valid"));

        var outcomes = await Task.WhenAll(TryUnlinkAsync(firstService, googleLinkId),
            TryUnlinkAsync(secondService, appleLinkId));

        Assert.That(outcomes.Count(value => value), Is.EqualTo(1));
        firstDb.ChangeTracker.Clear();
        Assert.That(await firstDb.FederatedIdentityLinks.CountAsync(value => value.UnlinkedAtUtc == null), Is.EqualTo(1));
        Assert.That(await firstDb.IdentityAuditEvents.CountAsync(value => value.Operation == "FEDERATED.IDENTITY.UNLINKED"
            && value.Result == "Succeeded"), Is.EqualTo(1));
        Assert.That(await firstDb.IdentityAuditEvents.CountAsync(value => value.Operation == "FEDERATED.IDENTITY.UNLINKED"
            && value.Result == "Rejected"), Is.EqualTo(1));
    }

    [Test]
    public async Task FederatedIdentityDatabaseGuards_RejectDirectSqlMutation()
    {
        var userId = Guid.NewGuid();
        var secondUserId = Guid.NewGuid();
        var subject = $"database-guard-{Guid.NewGuid():N}";
        var clock = new Mock<IClock>();
        clock.Setup(value => value.UtcNow).Returns(DateTimeOffset.UtcNow);
        var actorContext = new Mock<IAuthActorContext>();
        actorContext.Setup(value => value.ActorId).Returns(userId);
        await using var db = await AuthDbContextFactory.CreateAsync(
            PostgreSQLAuthenticationDatabase.ConnectionString, activeTenantId: Guid.NewGuid());
        await db.Database.EnsureDeletedAsync();
        await db.Database.MigrateAsync();
        db.Users.AddRange(
            new AuthUserEntity
            {
                UserId = userId, Email = $"database-guard-{Guid.NewGuid():N}@identity.test", PasswordHash = "hash"
            },
            new AuthUserEntity
            {
                UserId = secondUserId, Email = $"database-guard-other-{Guid.NewGuid():N}@identity.test", PasswordHash = "hash"
            });
        await db.SaveChangesAsync();
        var service = new AuthFederatedIdentityManagementService(db,
            [new StubFederatedAuthenticationProvider("Google", subject)], actorContext.Object, clock.Object);
        var linkId = await service.LinkAsync(new FederatedAuthenticationRequest("Google", "valid-credential"));
        await service.UnlinkAsync(linkId);

        await AssertDatabaseRejectsAsync(db,
            $"UPDATE \"Auth\".\"FederatedIdentities\" SET \"UserId\" = '{secondUserId:D}' WHERE \"Provider\" = 'Google' AND \"Subject\" = '{subject}'");
        await AssertDatabaseRejectsAsync(db,
            $"DELETE FROM \"Auth\".\"FederatedIdentities\" WHERE \"Provider\" = 'Google' AND \"Subject\" = '{subject}'");
        var deleteSubject = $"{subject}-delete";
        await db.Database.ExecuteSqlRawAsync(
            "INSERT INTO \"Auth\".\"FederatedIdentities\" (\"Provider\", \"Subject\", \"UserId\") VALUES ('DeleteProbe', {0}, CAST({1} AS uuid))", deleteSubject, secondUserId.ToString("D"));
        await AssertDatabaseRejectsAsync(db,
            $"DELETE FROM \"Auth\".\"FederatedIdentities\" WHERE \"Provider\" = 'DeleteProbe' AND \"Subject\" = '{subject}-delete'");

        await AssertDatabaseRejectsAsync(db,
            $"UPDATE \"Auth\".\"FederatedIdentityLinks\" SET \"UnlinkedAtUtc\" = NULL WHERE \"LinkId\" = '{linkId:D}'");
        await AssertDatabaseRejectsAsync(db,
            $"DELETE FROM \"Auth\".\"FederatedIdentityLinks\" WHERE \"LinkId\" = '{linkId:D}'");
    }

    private static async Task AssertDatabaseRejectsAsync(AuthDbContext db, string sql)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        try
        {
            await Assert.CatchAsync<DbException>(async () => await db.Database.ExecuteSqlRawAsync(sql));
        }
        finally
        {
            await transaction.RollbackAsync();
        }
    }

    private static async Task<bool> TryUnlinkAsync(IAuthFederatedIdentityManagementService service, Guid linkId)
    {
        try
        {
            await service.UnlinkAsync(linkId);
            return true;
        }
        catch (AuthFederatedIdentityLastAuthenticationMethodException)
        {
            return false;
        }
    }

    [Test]
    public async Task LinkAsync_RollsBackOwnershipAndLinkWhenSuccessfulAuditInsertFails()
    {
        var userId = Guid.NewGuid();
        var subject = $"audit-link-{Guid.NewGuid():N}";
        var clock = new Mock<IClock>();
        clock.Setup(value => value.UtcNow).Returns(DateTimeOffset.UtcNow);
        var actorContext = new Mock<IAuthActorContext>();
        actorContext.Setup(value => value.ActorId).Returns(userId);

        await using var db = await AuthDbContextFactory.CreateAsync(
            PostgreSQLAuthenticationDatabase.ConnectionString, activeTenantId: Guid.NewGuid());
        db.Users.Add(new AuthUserEntity
        {
            UserId = userId,
            Email = $"audit-link-{Guid.NewGuid():N}@identity.test",
            PasswordHash = "local-password-hash"
        });
        await db.SaveChangesAsync();
        await InstallAuditFailureTriggerAsync(db, "FEDERATED.IDENTITY.LINKED");

        var provider = new StubFederatedAuthenticationProvider("Google", subject);
        var service = new AuthFederatedIdentityManagementService(db, [provider], actorContext.Object, clock.Object);
        await Assert.ThrowsAsync<DbUpdateException>(async () =>
            await service.LinkAsync(new FederatedAuthenticationRequest("Google", "valid-credential")));

        db.ChangeTracker.Clear();
        Assert.That(await db.FederatedIdentities.AsNoTracking().AnyAsync(value => value.Provider == "Google" && value.Subject == subject), Is.False);
        Assert.That(await db.FederatedIdentityLinks.AsNoTracking().AnyAsync(value => value.Provider == "Google" && value.Subject == subject), Is.False);
        Assert.That(await db.IdentityAuditEvents.AsNoTracking().CountAsync(value => value.UserId == userId
            && value.Operation == "FEDERATED.IDENTITY.LINKED" && value.Result == "Rejected"), Is.EqualTo(1));
    }

    [Test]
    public async Task UnlinkAsync_RollsBackUnlinkWhenSuccessfulAuditInsertFails()
    {
        var userId = Guid.NewGuid();
        var subject = $"audit-unlink-{Guid.NewGuid():N}";
        var clock = new Mock<IClock>();
        clock.Setup(value => value.UtcNow).Returns(DateTimeOffset.UtcNow);
        var actorContext = new Mock<IAuthActorContext>();
        actorContext.Setup(value => value.ActorId).Returns(userId);

        await using var db = await AuthDbContextFactory.CreateAsync(
            PostgreSQLAuthenticationDatabase.ConnectionString, activeTenantId: Guid.NewGuid());
        db.Users.Add(new AuthUserEntity
        {
            UserId = userId,
            Email = $"audit-unlink-{Guid.NewGuid():N}@identity.test",
            PasswordHash = "local-password-hash"
        });
        await db.SaveChangesAsync();
        var provider = new StubFederatedAuthenticationProvider("Apple", subject);
        var service = new AuthFederatedIdentityManagementService(db, [provider], actorContext.Object, clock.Object);
        var linkId = await service.LinkAsync(new FederatedAuthenticationRequest("Apple", "valid-credential"));
        await InstallAuditFailureTriggerAsync(db, "FEDERATED.IDENTITY.UNLINKED");

        await Assert.ThrowsAsync<DbUpdateException>(async () => await service.UnlinkAsync(linkId));

        db.ChangeTracker.Clear();
        var persistedLink = await db.FederatedIdentityLinks.AsNoTracking().SingleAsync(value => value.LinkId == linkId);
        Assert.That(persistedLink.UnlinkedAtUtc, Is.Null);
        Assert.That(await db.IdentityAuditEvents.AsNoTracking().CountAsync(value => value.UserId == userId
            && value.Operation == "FEDERATED.IDENTITY.UNLINKED" && value.Result == "Rejected"), Is.EqualTo(1));
    }

    private static Task InstallAuditFailureTriggerAsync(AuthDbContext db, string operation)
    {
        var escapedOperation = operation.Replace("'", "''", StringComparison.Ordinal);
        var sql = """
            CREATE OR REPLACE FUNCTION "Auth"."RejectFederatedIdentityAuditInsert"() RETURNS trigger AS $$
            BEGIN
                IF NEW."Operation" = '{OPERATION}' AND NEW."Result" = 'Succeeded' THEN
                    RAISE EXCEPTION 'intentional federated identity audit failure';
                END IF;
                RETURN NEW;
            END;
            $$ LANGUAGE plpgsql;
            CREATE TRIGGER "TR_RejectFederatedIdentityAuditInsert"
            BEFORE INSERT ON "Auth"."IdentityAuditEvents"
            FOR EACH ROW EXECUTE FUNCTION "Auth"."RejectFederatedIdentityAuditInsert"();
            """;
        return db.Database.ExecuteSqlRawAsync(sql.Replace("{OPERATION}", escapedOperation, StringComparison.Ordinal));
    }

    private static async Task<bool> TryLinkAsync(IAuthFederatedIdentityManagementService service)
    {
        try
        {
            await service.LinkAsync(new FederatedAuthenticationRequest("Google", "valid-credential"));
            return true;
        }
        catch (AuthFederatedIdentityManagementException)
        {
            return false;
        }
    }

    private sealed class StubFederatedAuthenticationProvider(string provider, string subject)
        : IFederatedAuthenticationProvider
    {
        public string Provider { get; } = provider;

        public Task<Result<FederatedIdentity>> AuthenticateAsync(FederatedAuthenticationRequest request,
            CancellationToken cancellationToken = default)
            => Task.FromResult(Result<FederatedIdentity>.Success(new FederatedIdentity(Provider, subject, null)));
    }
}
