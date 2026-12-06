using KUKULCAN.SharedKernel.Abstractions;
using KUKULCAN.SharedKernel.Auth.Authorization;
using KUKULCAN.SharedKernel.Auth.Entities;
using KUKULCAN.SharedKernel.Auth.Persistence;
using KUKULCAN.SharedKernel.Database.Abstractions;
using KUKULCAN.SharedKernel.Database.Configuration;
using KUKULCAN.SharedKernel.DomainEvents.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Moq;
using NUnit.Framework;
using Testcontainers.PostgreSql;

namespace KUKULCAN.SharedKernel.Auth.PostgreSQL.Integration;

[TestFixture]
[NonParallelizable]
public sealed class AuthHumanActorResolutionIntegrationTests
{
    private PostgreSqlContainer? _database;

    [OneTimeSetUp]
    public async Task StartIsolatedDatabaseAsync()
    {
        _database = new PostgreSqlBuilder("postgres:18")
            .WithDatabase("kukulcan_auth_human_contract")
            .WithUsername("kukulcan")
            .WithPassword("Kukulcan1!")
            .Build();
        await _database.StartAsync();
    }

    [OneTimeTearDown]
    public async Task StopIsolatedDatabaseAsync()
    {
        if (_database is not null)
            await _database.DisposeAsync();
    }

    [Test]
    public async Task Persistence_RejectsHumanActorWhoseActorIdDoesNotEqualUserId()
    {
        var tenantId = Guid.NewGuid();
        var authenticatedUserId = Guid.NewGuid();
        var persistedOwnerUserId = Guid.NewGuid();
        var suffix = Guid.NewGuid().ToString("N");
        await using var context = CreateContext(tenantId);
        await context.Database.MigrateAsync();

        context.Users.Add(new AuthUserEntity
        {
            UserId = persistedOwnerUserId,
            Email = $"{suffix}@example.test",
            PasswordHash = "integration-test-hash",
            Actor = new AuthActorEntity
            {
                ActorId = authenticatedUserId,
                UserId = persistedOwnerUserId,
                ActorType = AuthActorType.Human,
                Code = $"HUMAN_{suffix}",
                Name = "Mismatched human actor",
                IsActive = true
            }
        });

        var exception = await Assert.ThrowsAsync<DbUpdateException>(async () =>
            await context.SaveChangesAsync());

        Assert.That(exception!.InnerException?.Message, Does.Contain("CK_AuthActors_TypeUser"));
    }

    [Test]
    public async Task CatalogAdministration_DeniesHumanActorWithoutMembershipInCurrentTenant()
    {
        var tenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var suffix = Guid.NewGuid().ToString("N");
        await using var context = CreateContext(tenantId);
        await context.Database.MigrateAsync();

        context.Users.Add(new AuthUserEntity
        {
            UserId = userId,
            Email = $"{suffix}@example.test",
            PasswordHash = "integration-test-hash"
        });
        context.TenantMemberships.Add(new AuthTenantMembershipEntity
        {
            UserId = userId,
            TenantId = otherTenantId
        });
        await context.SaveChangesAsync();

        var actorContext = new Mock<IAuthActorContext>(MockBehavior.Strict);
        actorContext.Setup(value => value.ActorId).Returns(userId);
        var authorization = new Mock<IAuthAuthorizationService>(MockBehavior.Strict);
        var service = new AuthCatalogAdministrationService(
            context, new TestTenantContext(tenantId), actorContext.Object, authorization.Object);

        await Assert.ThrowsAsync<AuthAuthorizationDeniedException>(async () =>
            await service.CreateModuleAsync("HUMAN_MEMBERSHIP_TEST", "Human module"));

        authorization.Verify(value => value.IsAuthorizedAsync(
            It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task CatalogAdministration_AllowsHumanActorOnlyWithinPersistedMembershipTenant()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var suffix = Guid.NewGuid().ToString("N");
        await using var context = CreateContext(tenantId);
        await context.Database.MigrateAsync();

        context.Users.Add(new AuthUserEntity
        {
            UserId = userId,
            Email = $"{suffix}@example.test",
            PasswordHash = "integration-test-hash"
        });
        context.TenantMemberships.Add(new AuthTenantMembershipEntity
        {
            UserId = userId,
            TenantId = tenantId
        });
        await context.SaveChangesAsync();

        var actorContext = new Mock<IAuthActorContext>(MockBehavior.Strict);
        actorContext.Setup(value => value.ActorId).Returns(userId);
        var authorization = new Mock<IAuthAuthorizationService>(MockBehavior.Strict);
        authorization.Setup(value => value.IsAuthorizedAsync(
                userId, tenantId, "AUTH", "AUTH.MODULE.MANAGE", It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        var service = new AuthCatalogAdministrationService(
            context, new TestTenantContext(tenantId), actorContext.Object, authorization.Object);

        var moduleId = await service.CreateModuleAsync("HUMAN_MEMBERSHIP_TEST", "Human module");

        Assert.That(moduleId, Is.Not.EqualTo(Guid.Empty));
        authorization.Verify(value => value.IsAuthorizedAsync(
            userId, tenantId, "AUTH", "AUTH.MODULE.MANAGE", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task RoleAssignmentService_DeniesHumanActorOutsideCurrentTenant()
    {
        var tenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var suffix = Guid.NewGuid().ToString("N");
        await using var context = CreateContext(tenantId);
        await context.Database.MigrateAsync();

        context.Users.Add(new AuthUserEntity
        {
            UserId = userId,
            Email = $"{suffix}@example.test",
            PasswordHash = "integration-test-hash"
        });
        context.TenantMemberships.Add(new AuthTenantMembershipEntity
        {
            UserId = userId,
            TenantId = otherTenantId
        });
        await context.SaveChangesAsync();

        var actorContext = new Mock<IAuthActorContext>(MockBehavior.Strict);
        actorContext.Setup(value => value.ActorId).Returns(userId);
        var authorization = new Mock<IAuthAuthorizationService>(MockBehavior.Strict);
        var service = new AuthRoleAssignmentService(
            context,
            new TestTenantContext(tenantId),
            new Mock<IClock>().Object,
            actorContext.Object,
            authorization.Object);

        await Assert.ThrowsAsync<AuthAuthorizationDeniedException>(async () =>
            await service.GetAssignmentsAsync(userId));

        authorization.Verify(value => value.IsAuthorizedAsync(
            It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    private AuthDbContext CreateContext(Guid tenantId) => new(
        Options.Create(new KukulcanDatabaseOptions
        {
            Provider = DatabaseProvider.PostgresSql,
            ConnectionString = _database!.GetConnectionString()
        }),
        new TestTenantContext(tenantId),
        new Mock<IClock>().Object,
        new Mock<IDomainEventDispatcher>().Object);

    private sealed class TestTenantContext(Guid tenantId) : ITenantContext
    {
        public Guid TenantId { get; } = tenantId;
    }
}
