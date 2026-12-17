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
using Testcontainers.MySql;

namespace KUKULCAN.SharedKernel.Auth.MySQL.Integration;

[TestFixture]
[NonParallelizable]
public sealed class AuthHumanActorAvailabilityIntegrationTests
{
    private MySqlContainer? _database;

    [OneTimeSetUp]
    public async Task StartIsolatedDatabaseAsync()
    {
        _database = new MySqlBuilder("mysql:8.4")
            .WithCommand("--log-bin-trust-function-creators=1")
            .WithDatabase("kukulcan_auth_human_availability")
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

    [SetUp]
    public async Task ResetIsolatedDatabaseAsync()
    {
        await using var context = CreateContext(Guid.NewGuid());
        await context.Database.EnsureDeletedAsync();
        await context.Database.MigrateAsync();
    }

    [Test]
    public async Task Persistence_RejectsHumanActorWhoseActorIdDoesNotEqualUserId()
    {
        var authenticatedUserId = Guid.NewGuid();
        var persistedOwnerUserId = Guid.NewGuid();
        var suffix = Guid.NewGuid().ToString("N");
        await using var context = CreateContext(Guid.NewGuid());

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

        await Assert.ThrowsAsync<DbUpdateException>(async () =>
            await context.SaveChangesAsync());
    }

    [TestCase(AuthActorType.Human, false, false, TestName = "Persistence_RejectsHumanActorWithoutUserId")]
    [TestCase(AuthActorType.Human, true, true, TestName = "Persistence_RejectsHumanActorWithDifferentActorAndUserIds")]
    [TestCase(AuthActorType.Service, true, false, TestName = "Persistence_RejectsServiceActorWithUserId")]
    [TestCase(AuthActorType.System, true, false, TestName = "Persistence_RejectsSystemActorWithUserId")]
    public async Task Persistence_EnforcesActorTypeAndUserIdConstraint(
        AuthActorType actorType,
        bool includeUserId,
        bool mismatchIds)
    {
        var userId = Guid.NewGuid();
        var actorId = mismatchIds || !includeUserId ? Guid.NewGuid() : userId;
        var suffix = Guid.NewGuid().ToString("N");
        await using var context = CreateContext(Guid.NewGuid());

        context.Users.Add(new AuthUserEntity
        {
            UserId = userId,
            Email = $"{suffix}@example.test",
            PasswordHash = "integration-test-hash"
        });
        context.Actors.Add(new AuthActorEntity
        {
            ActorId = actorId,
            UserId = includeUserId ? userId : null,
            ActorType = actorType,
            Code = $"INVALID_{suffix}",
            Name = "Invalid actor invariant",
            IsActive = true
        });

        var exception = await Assert.ThrowsAsync<DbUpdateException>(async () =>
            await context.SaveChangesAsync());

        Assert.That(exception!.InnerException!.GetType().FullName, Is.EqualTo("MySql.Data.MySqlClient.MySqlException"));
        Assert.That(exception.InnerException!.Message, Does.Contain("CK_AuthActors_TypeUser"));
    }

    [Test]
    public async Task RoleAssignmentService_RejectsSystemActor()
    {
        var tenantId = Guid.NewGuid();
        var systemActorId = Guid.Parse("00000000-0000-0000-0000-000000000001");
        await using var context = CreateContext(tenantId);
        Assert.That(await context.Actors.AnyAsync(value => value.ActorId == systemActorId
            && value.ActorType == AuthActorType.System), Is.True);

        var actorContext = new Mock<IAuthActorContext>(MockBehavior.Strict);
        actorContext.Setup(value => value.ActorId).Returns(systemActorId);
        var authorization = new Mock<IAuthAuthorizationService>(MockBehavior.Strict);
        var service = new AuthRoleAssignmentService(
            context,
            new TestTenantContext(tenantId),
            new Mock<IClock>().Object,
            actorContext.Object,
            authorization.Object);

        await Assert.ThrowsAsync<AuthActorUnavailableException>(async () =>
            await service.GetAssignmentsAsync(Guid.NewGuid()));

        authorization.Verify(value => value.IsAuthorizedAsync(
            It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task CatalogAdministration_RejectsEmptyActorId()
    {
        var tenantId = Guid.NewGuid();
        await using var context = CreateContext(tenantId);
        var actorContext = new Mock<IAuthActorContext>(MockBehavior.Strict);
        actorContext.Setup(value => value.ActorId).Returns(Guid.Empty);
        var authorization = new Mock<IAuthAuthorizationService>(MockBehavior.Strict);
        var service = new AuthCatalogAdministrationService(
            context, new TestTenantContext(tenantId), actorContext.Object, authorization.Object);

        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await service.CreateModuleAsync("EMPTY_ACTOR_ID", "Must not be created"));

        authorization.Verify(value => value.IsAuthorizedAsync(
            It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<CancellationToken>()), Times.Never);
        Assert.That(await context.Modules.AnyAsync(value => value.Code == "EMPTY_ACTOR_ID"), Is.False);
    }

    [Test]
    public async Task RoleAssignmentService_RejectsEmptyActorId()
    {
        var tenantId = Guid.NewGuid();
        await using var context = CreateContext(tenantId);
        var actorContext = new Mock<IAuthActorContext>(MockBehavior.Strict);
        actorContext.Setup(value => value.ActorId).Returns(Guid.Empty);
        var authorization = new Mock<IAuthAuthorizationService>(MockBehavior.Strict);
        var service = new AuthRoleAssignmentService(
            context, new TestTenantContext(tenantId), new Mock<IClock>().Object,
            actorContext.Object, authorization.Object);

        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await service.GetAssignmentsAsync(Guid.NewGuid()));

        authorization.Verify(value => value.IsAuthorizedAsync(
            It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task CatalogAdministration_RejectsEmptyTenantContextForHumanActor()
    {
        var actorId = Guid.NewGuid();
        await using var context = CreateContext(Guid.Empty);
        await PersistHumanActorAsync(context, actorId, isActive: true);
        var actorContext = new Mock<IAuthActorContext>(MockBehavior.Strict);
        actorContext.Setup(value => value.ActorId).Returns(actorId);
        var authorization = new Mock<IAuthAuthorizationService>(MockBehavior.Strict);
        var service = new AuthCatalogAdministrationService(
            context, new TestTenantContext(Guid.Empty), actorContext.Object, authorization.Object);

        await Assert.ThrowsAsync<AuthActorUnavailableException>(async () =>
            await service.CreateModuleAsync("EMPTY_TENANT_CATALOG", "Must not be created"));

        authorization.Verify(value => value.IsAuthorizedAsync(
            It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<CancellationToken>()), Times.Never);
        Assert.That(await context.Modules.AnyAsync(value => value.Code == "EMPTY_TENANT_CATALOG"), Is.False);
    }

    [Test]
    public async Task RoleAssignmentService_RejectsEmptyTenantContext()
    {
        await using var context = CreateContext(Guid.Empty);
        var actorContext = new Mock<IAuthActorContext>(MockBehavior.Strict);
        actorContext.Setup(value => value.ActorId).Returns(Guid.NewGuid());
        var authorization = new Mock<IAuthAuthorizationService>(MockBehavior.Strict);
        var service = new AuthRoleAssignmentService(
            context, new TestTenantContext(Guid.Empty), new Mock<IClock>().Object,
            actorContext.Object, authorization.Object);

        await Assert.ThrowsAsync<AuthTenantContextMismatchException>(async () =>
            await service.GetAssignmentsAsync(Guid.NewGuid()));

        authorization.Verify(value => value.IsAuthorizedAsync(
            It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestCase(false, false, TestName = "CatalogAdministration_RejectsMissingHumanActor")]
    [TestCase(true, false, TestName = "CatalogAdministration_RejectsInactiveHumanActor")]
    public async Task CatalogAdministration_RejectsMissingOrInactiveHumanActor(
        bool actorExists,
        bool actorIsActive)
    {
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        await using var context = CreateContext(tenantId);
        if (actorExists)
            await PersistHumanActorAsync(context, actorId, actorIsActive);

        var actorContext = new Mock<IAuthActorContext>(MockBehavior.Strict);
        actorContext.Setup(value => value.ActorId).Returns(actorId);
        var authorization = new Mock<IAuthAuthorizationService>(MockBehavior.Strict);
        var service = new AuthCatalogAdministrationService(
            context, new TestTenantContext(tenantId), actorContext.Object, authorization.Object);

        await Assert.ThrowsAsync<AuthActorUnavailableException>(async () =>
            await service.CreateModuleAsync("HUMAN_ACTOR_UNAVAILABLE", "Must not be created"));

        authorization.Verify(value => value.IsAuthorizedAsync(
            It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<CancellationToken>()), Times.Never);
        Assert.That(await context.Modules.AnyAsync(value => value.Code == "HUMAN_ACTOR_UNAVAILABLE"), Is.False);
    }

    [TestCase(false, false, TestName = "RoleAssignmentService_RejectsMissingHumanActor")]
    [TestCase(true, false, TestName = "RoleAssignmentService_RejectsInactiveHumanActor")]
    public async Task RoleAssignmentService_RejectsMissingOrInactiveHumanActor(
        bool actorExists,
        bool actorIsActive)
    {
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        await using var context = CreateContext(tenantId);
        if (actorExists)
            await PersistHumanActorAsync(context, actorId, actorIsActive);

        var actorContext = new Mock<IAuthActorContext>(MockBehavior.Strict);
        actorContext.Setup(value => value.ActorId).Returns(actorId);
        var authorization = new Mock<IAuthAuthorizationService>(MockBehavior.Strict);
        var service = new AuthRoleAssignmentService(
            context,
            new TestTenantContext(tenantId),
            new Mock<IClock>().Object,
            actorContext.Object,
            authorization.Object);

        await Assert.ThrowsAsync<AuthActorUnavailableException>(async () =>
            await service.GetAssignmentsAsync(Guid.NewGuid()));

        authorization.Verify(value => value.IsAuthorizedAsync(
            It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task CatalogAdministration_DeniesHumanActorWhoseMembershipBelongsToAnotherTenant()
    {
        var tenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        await using var context = CreateContext(tenantId);
        await PersistHumanActorWithMembershipAsync(context, userId, otherTenantId);

        var actorContext = new Mock<IAuthActorContext>(MockBehavior.Strict);
        actorContext.Setup(value => value.ActorId).Returns(userId);
        var authorization = new Mock<IAuthAuthorizationService>(MockBehavior.Strict);
        var service = new AuthCatalogAdministrationService(
            context, new TestTenantContext(tenantId), actorContext.Object, authorization.Object);

        await Assert.ThrowsAsync<AuthAuthorizationDeniedException>(async () =>
            await service.CreateModuleAsync("HUMAN_OTHER_TENANT", "Must not be created"));

        authorization.Verify(value => value.IsAuthorizedAsync(
            It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task CatalogAdministration_AllowsHumanActorWithMembershipInCurrentTenant()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        await using var context = CreateContext(tenantId);
        await PersistHumanActorWithMembershipAsync(context, userId, tenantId);

        var actorContext = new Mock<IAuthActorContext>(MockBehavior.Strict);
        actorContext.Setup(value => value.ActorId).Returns(userId);
        var authorization = new Mock<IAuthAuthorizationService>(MockBehavior.Strict);
        authorization.Setup(value => value.IsAuthorizedAsync(
                userId, tenantId, "AUTH", "AUTH.MODULE.MANAGE", It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        var service = new AuthCatalogAdministrationService(
            context, new TestTenantContext(tenantId), actorContext.Object, authorization.Object);

        var moduleId = await service.CreateModuleAsync("HUMAN_TENANT_MEMBER", "Tenant member module");

        Assert.That(moduleId, Is.Not.EqualTo(Guid.Empty));
        authorization.Verify(value => value.IsAuthorizedAsync(
            userId, tenantId, "AUTH", "AUTH.MODULE.MANAGE", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task RoleAssignmentService_DeniesHumanActorWhoseMembershipBelongsToAnotherTenant()
    {
        var tenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        await using var context = CreateContext(tenantId);
        await PersistHumanActorWithMembershipAsync(context, userId, otherTenantId);

        var actorContext = new Mock<IAuthActorContext>(MockBehavior.Strict);
        actorContext.Setup(value => value.ActorId).Returns(userId);
        var authorization = new Mock<IAuthAuthorizationService>(MockBehavior.Strict);
        var service = new AuthRoleAssignmentService(
            context, new TestTenantContext(tenantId), new Mock<IClock>().Object,
            actorContext.Object, authorization.Object);

        await Assert.ThrowsAsync<AuthAuthorizationDeniedException>(async () =>
            await service.GetAssignmentsAsync(userId));

        authorization.Verify(value => value.IsAuthorizedAsync(
            It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task RoleAssignmentService_AllowsHumanActorWithMembershipInCurrentTenant()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        await using var context = CreateContext(tenantId);
        await PersistHumanActorWithMembershipAsync(context, userId, tenantId);

        var actorContext = new Mock<IAuthActorContext>(MockBehavior.Strict);
        actorContext.Setup(value => value.ActorId).Returns(userId);
        var authorization = new Mock<IAuthAuthorizationService>(MockBehavior.Strict);
        authorization.Setup(value => value.IsAuthorizedAsync(
                userId, tenantId, "AUTH", "AUTH.ROLE_ASSIGNMENT.READ", It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        var service = new AuthRoleAssignmentService(
            context, new TestTenantContext(tenantId), new Mock<IClock>().Object,
            actorContext.Object, authorization.Object);

        var assignments = await service.GetAssignmentsAsync(userId);

        Assert.That(assignments, Is.Empty);
        authorization.Verify(value => value.IsAuthorizedAsync(
            userId, tenantId, "AUTH", "AUTH.ROLE_ASSIGNMENT.READ", It.IsAny<CancellationToken>()), Times.Once);
    }

    private static async Task PersistHumanActorWithMembershipAsync(
        AuthDbContext context,
        Guid userId,
        Guid membershipTenantId)
    {
        await PersistHumanActorAsync(context, userId, isActive: true);
        context.TenantMemberships.Add(new AuthTenantMembershipEntity
        {
            UserId = userId,
            TenantId = membershipTenantId
        });
        await context.SaveChangesAsync();
    }

    [Test]
    public async Task Authorization_ValidatesHumanContextWithoutRequiringRbacAssignments()
    {
        var tenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        var validUserId = Guid.NewGuid();
        var inactiveUserId = Guid.NewGuid();
        var deletedUserId = Guid.NewGuid();
        var disabledActorUserId = Guid.NewGuid();
        var noMembershipUserId = Guid.NewGuid();
        await using var context = CreateContext(tenantId);

        context.Users.AddRange(
            new AuthUserEntity
            {
                UserId = validUserId,
                Email = $"{Guid.NewGuid():N}@human-context.test",
                Actor = new AuthActorEntity
                {
                    ActorId = validUserId,
                    UserId = validUserId,
                    ActorType = AuthActorType.Human,
                    Code = $"HUMAN_{Guid.NewGuid():N}"
                }
            },
            new AuthUserEntity
            {
                UserId = inactiveUserId,
                Email = $"{Guid.NewGuid():N}@human-context.test",
                IsActive = false,
                Actor = new AuthActorEntity
                {
                    ActorId = inactiveUserId,
                    UserId = inactiveUserId,
                    ActorType = AuthActorType.Human,
                    Code = $"HUMAN_{Guid.NewGuid():N}"
                }
            },
            new AuthUserEntity
            {
                UserId = deletedUserId,
                Email = $"{Guid.NewGuid():N}@human-context.test",
                DeletedAtUtc = DateTimeOffset.UtcNow,
                Actor = new AuthActorEntity
                {
                    ActorId = deletedUserId,
                    UserId = deletedUserId,
                    ActorType = AuthActorType.Human,
                    Code = $"HUMAN_{Guid.NewGuid():N}"
                }
            },
            new AuthUserEntity
            {
                UserId = noMembershipUserId,
                Email = $"{Guid.NewGuid():N}@human-context.test"
            },
            new AuthUserEntity
            {
                UserId = disabledActorUserId,
                Email = $"{Guid.NewGuid():N}@human-context.test",
                Actor = new AuthActorEntity
                {
                    ActorId = disabledActorUserId,
                    UserId = disabledActorUserId,
                    ActorType = AuthActorType.Human,
                    Code = $"HUMAN_{Guid.NewGuid():N}",
                    IsActive = false
                }
            });
        context.TenantMemberships.AddRange(
            new AuthTenantMembershipEntity { UserId = validUserId, TenantId = tenantId },
            new AuthTenantMembershipEntity { UserId = inactiveUserId, TenantId = tenantId },
            new AuthTenantMembershipEntity { UserId = deletedUserId, TenantId = tenantId },
            new AuthTenantMembershipEntity { UserId = disabledActorUserId, TenantId = tenantId });
        await context.SaveChangesAsync();

        var service = new AuthAuthorizationService(
            context,
            new TestTenantContext(tenantId),
            new Mock<IClock>(MockBehavior.Strict).Object);

        Assert.That(await service.IsHumanContextValidAsync(validUserId, tenantId), Is.True,
            "A valid HUMAN identity with tenant membership must resolve even without any RBAC role or permission.");
        Assert.That(await service.IsHumanContextValidAsync(inactiveUserId, tenantId), Is.False);
        Assert.That(await service.IsHumanContextValidAsync(deletedUserId, tenantId), Is.False);
        Assert.That(await service.IsHumanContextValidAsync(disabledActorUserId, tenantId), Is.False);
        Assert.That(await service.IsHumanContextValidAsync(noMembershipUserId, tenantId), Is.False);
        Assert.That(await service.IsHumanContextValidAsync(validUserId, otherTenantId), Is.False,
            "A tenant different from the trusted context must be rejected.");

        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await service.IsHumanContextValidAsync(Guid.Empty, tenantId));
        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await service.IsHumanContextValidAsync(validUserId, Guid.Empty));

        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        await Assert.ThrowsAsync<OperationCanceledException>(async () =>
            await service.IsHumanContextValidAsync(validUserId, tenantId, cancellation.Token));
    }

    private AuthDbContext CreateContext(Guid tenantId) => new(
        Options.Create(new KukulcanDatabaseOptions
        {
            Provider = DatabaseProvider.MySql,
            ConnectionString = _database!.GetConnectionString()
        }),
        new TestTenantContext(tenantId),
        new Mock<IClock>().Object,
        new Mock<IDomainEventDispatcher>().Object);

    [Test]
    public async Task CatalogAdministration_AllowsActiveServiceActorWithoutHumanAuthorization()
    {
        var tenantId = Guid.NewGuid();
        await using var context = CreateContext(tenantId);
        var serviceActorId = await PersistServiceActorAsync(context, isActive: true);
        var actorContext = new Mock<IAuthActorContext>(MockBehavior.Strict);
        actorContext.Setup(value => value.ActorId).Returns(serviceActorId);
        var authorization = new Mock<IAuthAuthorizationService>(MockBehavior.Strict);
        var service = new AuthCatalogAdministrationService(
            context, new TestTenantContext(tenantId), actorContext.Object, authorization.Object);

        var modules = await service.GetModulesAsync();

        Assert.That(modules, Is.Not.Empty);
        authorization.Verify(value => value.IsAuthorizedAsync(
            It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task RoleAssignmentService_AllowsActiveServiceActorToReadTenantAssignmentsWithoutHumanAuthorization()
    {
        var tenantId = Guid.NewGuid();
        var targetUserId = Guid.NewGuid();
        await using var context = CreateContext(tenantId);
        var serviceActorId = await PersistServiceActorAsync(context, isActive: true);
        var suffix = Guid.NewGuid().ToString("N");
        context.Users.Add(new AuthUserEntity
        {
            UserId = targetUserId,
            Email = $"{suffix}@example.test",
            PasswordHash = "integration-test-hash"
        });
        context.TenantMemberships.Add(new AuthTenantMembershipEntity
        {
            UserId = targetUserId,
            TenantId = tenantId
        });
        await context.SaveChangesAsync();

        var actorContext = new Mock<IAuthActorContext>(MockBehavior.Strict);
        actorContext.Setup(value => value.ActorId).Returns(serviceActorId);
        var authorization = new Mock<IAuthAuthorizationService>(MockBehavior.Strict);
        var service = new AuthRoleAssignmentService(
            context, new TestTenantContext(tenantId), new Mock<IClock>().Object,
            actorContext.Object, authorization.Object);

        var assignments = await service.GetAssignmentsAsync(targetUserId);

        Assert.That(assignments, Is.Empty);
        authorization.Verify(value => value.IsAuthorizedAsync(
            It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task RoleAssignmentService_ServiceActorCanAssignAndRevokeWithoutHumanPermissions()
    {
        var tenantId = Guid.NewGuid();
        var targetUserId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        await using var context = CreateContext(tenantId);
        var serviceActorId = await PersistServiceActorAsync(context, isActive: true);
        var suffix = Guid.NewGuid().ToString("N");
        context.Users.Add(new AuthUserEntity
        {
            UserId = targetUserId,
            Email = $"{suffix}@example.test",
            PasswordHash = "integration-test-hash"
        });
        context.TenantMemberships.Add(new AuthTenantMembershipEntity
        {
            UserId = targetUserId,
            TenantId = tenantId
        });
        await context.SaveChangesAsync();

        var actorContext = new Mock<IAuthActorContext>(MockBehavior.Strict);
        actorContext.Setup(value => value.ActorId).Returns(serviceActorId);
        var authorization = new Mock<IAuthAuthorizationService>(MockBehavior.Strict);
        var clock = new Mock<IClock>(MockBehavior.Strict);
        clock.Setup(value => value.UtcNow).Returns(now);
        var service = new AuthRoleAssignmentService(
            context, new TestTenantContext(tenantId), clock.Object,
            actorContext.Object, authorization.Object);
        var roleId = Guid.Parse("20000000-0000-0000-0000-000000000001");

        var assignmentId = await service.AssignRoleAsync(
            targetUserId, tenantId, roleId, reason: "SERVICE profile integration grant");
        var assignment = await context.RoleAssignments.SingleAsync(value => value.AssignmentId == assignmentId);
        Assert.That(assignment.AssignedByActorId, Is.EqualTo(serviceActorId));
        Assert.That(assignment.AssignedAtUtc, Is.EqualTo(now));

        await service.RevokeRoleAsync(assignmentId, "SERVICE profile integration revoke");
        var revoked = await context.RoleAssignments.SingleAsync(value => value.AssignmentId == assignmentId);
        Assert.That(revoked.RevokedByActorId, Is.EqualTo(serviceActorId));
        Assert.That(revoked.RevokedAtUtc, Is.EqualTo(now));
        Assert.That(revoked.RevocationReason, Is.EqualTo("SERVICE profile integration revoke"));
        authorization.Verify(value => value.IsAuthorizedAsync(
            It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task Services_RejectInactiveServiceActor()
    {
        var tenantId = Guid.NewGuid();
        var targetUserId = Guid.NewGuid();
        await using var context = CreateContext(tenantId);
        var serviceActorId = await PersistServiceActorAsync(context, isActive: false);
        var suffix = Guid.NewGuid().ToString("N");
        context.Users.Add(new AuthUserEntity
        {
            UserId = targetUserId,
            Email = $"{suffix}@example.test",
            PasswordHash = "integration-test-hash"
        });
        context.TenantMemberships.Add(new AuthTenantMembershipEntity
        {
            UserId = targetUserId,
            TenantId = tenantId
        });
        await context.SaveChangesAsync();

        var actorContext = new Mock<IAuthActorContext>(MockBehavior.Strict);
        actorContext.Setup(value => value.ActorId).Returns(serviceActorId);
        var authorization = new Mock<IAuthAuthorizationService>(MockBehavior.Strict);
        var catalogService = new AuthCatalogAdministrationService(
            context, new TestTenantContext(tenantId), actorContext.Object, authorization.Object);
        var assignmentService = new AuthRoleAssignmentService(
            context, new TestTenantContext(tenantId), new Mock<IClock>().Object,
            actorContext.Object, authorization.Object);

        await Assert.ThrowsAsync<AuthActorUnavailableException>(async () =>
            await catalogService.GetModulesAsync());
        await Assert.ThrowsAsync<AuthActorUnavailableException>(async () =>
            await assignmentService.GetAssignmentsAsync(targetUserId));
        authorization.Verify(value => value.IsAuthorizedAsync(
            It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task RoleAssignmentService_HumanGrantWithoutAssignPermissionCreatesNoAssignment()
    {
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var targetUserId = Guid.NewGuid();
        await using var context = CreateContext(tenantId);
        await PersistHumanActorWithMembershipAsync(context, actorId, tenantId);
        var suffix = Guid.NewGuid().ToString("N");
        context.Users.Add(new AuthUserEntity { UserId = targetUserId, Email = $"{suffix}@example.test", PasswordHash = "integration-test-hash" });
        context.TenantMemberships.Add(new AuthTenantMembershipEntity { UserId = targetUserId, TenantId = tenantId });
        await context.SaveChangesAsync();
        var actorContext = new Mock<IAuthActorContext>(MockBehavior.Strict);
        actorContext.Setup(value => value.ActorId).Returns(actorId);
        var authorization = new Mock<IAuthAuthorizationService>(MockBehavior.Strict);
        authorization.Setup(value => value.IsAuthorizedAsync(actorId, tenantId, "AUTH", "AUTH.ROLE_ASSIGNMENT.ASSIGN", It.IsAny<CancellationToken>())).ReturnsAsync(false);
        var service = new AuthRoleAssignmentService(context, new TestTenantContext(tenantId), new Mock<IClock>().Object, actorContext.Object, authorization.Object);

        await Assert.ThrowsAsync<AuthAuthorizationDeniedException>(async () => await service.AssignRoleAsync(
            targetUserId, tenantId, Guid.Parse("20000000-0000-0000-0000-000000000001")));

        Assert.That(await context.RoleAssignments.CountAsync(value => value.UserId == targetUserId), Is.Zero);
        authorization.Verify(value => value.IsAuthorizedAsync(actorId, tenantId, "AUTH", "AUTH.ROLE_ASSIGNMENT.ASSIGN", It.IsAny<CancellationToken>()), Times.Once);
        authorization.Verify(value => value.IsAuthorizedAsync(actorId, tenantId, "AUTH", It.Is<string>(code => code != "AUTH.ROLE_ASSIGNMENT.ASSIGN"), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task RoleAssignmentService_HumanGrantRejectsTargetOutsideCurrentTenantBeforeAuthorization()
    {
        var tenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var targetUserId = Guid.NewGuid();
        await using var context = CreateContext(tenantId);
        await PersistHumanActorWithMembershipAsync(context, actorId, tenantId);
        var suffix = Guid.NewGuid().ToString("N");
        context.Users.Add(new AuthUserEntity { UserId = targetUserId, Email = $"{suffix}@example.test", PasswordHash = "integration-test-hash" });
        context.TenantMemberships.Add(new AuthTenantMembershipEntity { UserId = targetUserId, TenantId = otherTenantId });
        await context.SaveChangesAsync();
        var actorContext = new Mock<IAuthActorContext>(MockBehavior.Strict);
        actorContext.Setup(value => value.ActorId).Returns(actorId);
        var authorization = new Mock<IAuthAuthorizationService>(MockBehavior.Strict);
        var service = new AuthRoleAssignmentService(context, new TestTenantContext(tenantId), new Mock<IClock>().Object, actorContext.Object, authorization.Object);

        await Assert.ThrowsAsync<AuthTenantMembershipException>(async () => await service.AssignRoleAsync(
            targetUserId, tenantId, Guid.Parse("20000000-0000-0000-0000-000000000001")));

        Assert.That(await context.RoleAssignments.CountAsync(value => value.UserId == targetUserId), Is.Zero);
        authorization.Verify(value => value.IsAuthorizedAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task RoleAssignmentService_HumanGrantRequiresAssignAndEveryPermissionInTargetRole()
    {
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var targetUserId = Guid.NewGuid();
        await using var context = CreateContext(tenantId);
        await PersistHumanActorWithMembershipAsync(context, actorId, tenantId);
        var suffix = Guid.NewGuid().ToString("N");
        context.Users.Add(new AuthUserEntity
        {
            UserId = targetUserId,
            Email = $"{suffix}@example.test",
            PasswordHash = "integration-test-hash"
        });
        context.TenantMemberships.Add(new AuthTenantMembershipEntity { UserId = targetUserId, TenantId = tenantId });
        await context.SaveChangesAsync();

        var actorContext = new Mock<IAuthActorContext>(MockBehavior.Strict);
        actorContext.Setup(value => value.ActorId).Returns(actorId);
        var authorization = new Mock<IAuthAuthorizationService>(MockBehavior.Strict);
        authorization.Setup(value => value.IsAuthorizedAsync(
                actorId, tenantId, "AUTH", "AUTH.ROLE_ASSIGNMENT.ASSIGN", It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        authorization.Setup(value => value.IsAuthorizedAsync(
                actorId, tenantId, "AUTH", It.Is<string>(code => code != "AUTH.ROLE_ASSIGNMENT.ASSIGN"), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid _, Guid _, string _, string code, CancellationToken _) => code != "AUTH.ROLE.MANAGE");
        var service = new AuthRoleAssignmentService(
            context, new TestTenantContext(tenantId), new Mock<IClock>().Object,
            actorContext.Object, authorization.Object);

        await Assert.ThrowsAsync<AuthAuthorizationDeniedException>(async () =>
            await service.AssignRoleAsync(targetUserId, tenantId,
                Guid.Parse("20000000-0000-0000-0000-000000000001")));

        Assert.That(await context.RoleAssignments.CountAsync(value => value.UserId == targetUserId), Is.Zero);
        authorization.Verify(value => value.IsAuthorizedAsync(
            actorId, tenantId, "AUTH", "AUTH.ROLE_ASSIGNMENT.ASSIGN", It.IsAny<CancellationToken>()), Times.Once);
        authorization.Verify(value => value.IsAuthorizedAsync(
            actorId, tenantId, "AUTH", "AUTH.ROLE.MANAGE", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task RoleAssignmentService_HumanGrantPersistsTrustedActorAfterAllDelegationChecksPass()
    {
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var targetUserId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        await using var context = CreateContext(tenantId);
        await PersistHumanActorWithMembershipAsync(context, actorId, tenantId);
        var suffix = Guid.NewGuid().ToString("N");
        context.Users.Add(new AuthUserEntity { UserId = targetUserId, Email = $"{suffix}@example.test", PasswordHash = "integration-test-hash" });
        context.TenantMemberships.Add(new AuthTenantMembershipEntity { UserId = targetUserId, TenantId = tenantId });
        await context.SaveChangesAsync();

        var actorContext = new Mock<IAuthActorContext>(MockBehavior.Strict);
        actorContext.Setup(value => value.ActorId).Returns(actorId);
        var authorization = new Mock<IAuthAuthorizationService>(MockBehavior.Strict);
        authorization.Setup(value => value.IsAuthorizedAsync(
            actorId, tenantId, It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var clock = new Mock<IClock>(MockBehavior.Strict);
        clock.Setup(value => value.UtcNow).Returns(now);
        var service = new AuthRoleAssignmentService(context, new TestTenantContext(tenantId), clock.Object, actorContext.Object, authorization.Object);

        var assignmentId = await service.AssignRoleAsync(targetUserId, tenantId,
            Guid.Parse("20000000-0000-0000-0000-000000000001"), reason: "HUMAN authorized delegation");
        var assignment = await context.RoleAssignments.SingleAsync(value => value.AssignmentId == assignmentId);
        Assert.That(assignment.AssignedByActorId, Is.EqualTo(actorId));
        Assert.That(assignment.AssignedAtUtc, Is.EqualTo(now));
        Assert.That(assignment.AssignmentReason, Is.EqualTo("HUMAN authorized delegation"));
        Assert.That(authorization.Invocations.Count(invocation => invocation.Method.Name == nameof(IAuthAuthorizationService.IsAuthorizedAsync)), Is.EqualTo(7));
        foreach (var permission in new[] { "AUTH.MODULE.MANAGE", "AUTH.PERMISSION.MANAGE", "AUTH.ROLE.MANAGE", "AUTH.ROLE_ASSIGNMENT.READ", "AUTH.ROLE_ASSIGNMENT.REVOKE" })
            authorization.Verify(value => value.IsAuthorizedAsync(actorId, tenantId, "AUTH", permission, It.IsAny<CancellationToken>()), Times.Once);
        authorization.Verify(value => value.IsAuthorizedAsync(actorId, tenantId, "AUTH", "AUTH.ROLE_ASSIGNMENT.ASSIGN", It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Test]
    public async Task RoleAssignmentService_HumanRevocationDenialLeavesPersistedHistoryUnchanged()
    {
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var targetUserId = Guid.NewGuid();
        var assignmentId = Guid.NewGuid();
        var assignedAt = DateTimeOffset.UtcNow.AddMinutes(-10);
        await using var context = CreateContext(tenantId);
        await PersistHumanActorWithMembershipAsync(context, actorId, tenantId);
        var suffix = Guid.NewGuid().ToString("N");
        context.Users.Add(new AuthUserEntity { UserId = targetUserId, Email = $"{suffix}@example.test", PasswordHash = "integration-test-hash" });
        context.TenantMemberships.Add(new AuthTenantMembershipEntity { UserId = targetUserId, TenantId = tenantId });
        context.RoleAssignments.Add(new AuthRoleAssignmentEntity
        {
            AssignmentId = assignmentId, UserId = targetUserId, TenantId = tenantId,
            RoleId = Guid.Parse("20000000-0000-0000-0000-000000000001"),
            AssignedByActorId = Guid.Parse("00000000-0000-0000-0000-000000000001"), AssignedAtUtc = assignedAt,
            AssignmentReason = "Original grant"
        });
        await context.SaveChangesAsync();

        var actorContext = new Mock<IAuthActorContext>(MockBehavior.Strict);
        actorContext.Setup(value => value.ActorId).Returns(actorId);
        var authorization = new Mock<IAuthAuthorizationService>(MockBehavior.Strict);
        authorization.Setup(value => value.IsAuthorizedAsync(actorId, tenantId, "AUTH", "AUTH.ROLE_ASSIGNMENT.REVOKE", It.IsAny<CancellationToken>())).ReturnsAsync(false);
        var service = new AuthRoleAssignmentService(context, new TestTenantContext(tenantId), new Mock<IClock>().Object, actorContext.Object, authorization.Object);

        await Assert.ThrowsAsync<AuthAuthorizationDeniedException>(async () => await service.RevokeRoleAsync(assignmentId, "Unauthorized revoke"));
        var persisted = await context.RoleAssignments.SingleAsync(value => value.AssignmentId == assignmentId);
        Assert.That(persisted.RevokedAtUtc, Is.Null);
        Assert.That(persisted.RevokedByActorId, Is.Null);
        Assert.That(persisted.AssignedByActorId, Is.EqualTo(Guid.Parse("00000000-0000-0000-0000-000000000001")));
        Assert.That(persisted.AssignedAtUtc, Is.EqualTo(assignedAt));
        Assert.That(persisted.AssignmentReason, Is.EqualTo("Original grant"));
    }

    [Test]
    public async Task RoleAssignmentService_HumanRevocationPersistsActorAndPreservesOriginalGrant()
    {
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var targetUserId = Guid.NewGuid();
        var assignmentId = Guid.NewGuid();
        var assignedAt = DateTimeOffset.UtcNow.AddMinutes(-10);
        var revokedAt = DateTimeOffset.UtcNow;
        await using var context = CreateContext(tenantId);
        await PersistHumanActorWithMembershipAsync(context, actorId, tenantId);
        var suffix = Guid.NewGuid().ToString("N");
        context.Users.Add(new AuthUserEntity { UserId = targetUserId, Email = $"{suffix}@example.test", PasswordHash = "integration-test-hash" });
        context.TenantMemberships.Add(new AuthTenantMembershipEntity { UserId = targetUserId, TenantId = tenantId });
        context.RoleAssignments.Add(new AuthRoleAssignmentEntity
        {
            AssignmentId = assignmentId, UserId = targetUserId, TenantId = tenantId,
            RoleId = Guid.Parse("20000000-0000-0000-0000-000000000001"),
            AssignedByActorId = Guid.Parse("00000000-0000-0000-0000-000000000001"), AssignedAtUtc = assignedAt,
            AssignmentReason = "Original grant"
        });
        await context.SaveChangesAsync();

        var actorContext = new Mock<IAuthActorContext>(MockBehavior.Strict);
        actorContext.Setup(value => value.ActorId).Returns(actorId);
        var authorization = new Mock<IAuthAuthorizationService>(MockBehavior.Strict);
        authorization.Setup(value => value.IsAuthorizedAsync(actorId, tenantId, "AUTH", "AUTH.ROLE_ASSIGNMENT.REVOKE", It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var clock = new Mock<IClock>(MockBehavior.Strict);
        clock.Setup(value => value.UtcNow).Returns(revokedAt);
        var service = new AuthRoleAssignmentService(context, new TestTenantContext(tenantId), clock.Object, actorContext.Object, authorization.Object);

        await service.RevokeRoleAsync(assignmentId, "Authorized HUMAN revoke");
        var persisted = await context.RoleAssignments.SingleAsync(value => value.AssignmentId == assignmentId);
        Assert.That(persisted.RevokedByActorId, Is.EqualTo(actorId));
        Assert.That(persisted.RevokedAtUtc, Is.EqualTo(revokedAt));
        Assert.That(persisted.RevocationReason, Is.EqualTo("Authorized HUMAN revoke"));
        Assert.That(persisted.AssignedByActorId, Is.EqualTo(Guid.Parse("00000000-0000-0000-0000-000000000001")));
        Assert.That(persisted.AssignedAtUtc, Is.EqualTo(assignedAt));
        Assert.That(persisted.AssignmentReason, Is.EqualTo("Original grant"));
        authorization.Verify(value => value.IsAuthorizedAsync(actorId, tenantId, "AUTH", "AUTH.ROLE_ASSIGNMENT.REVOKE", It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestCase(false, false, true, TestName = "RoleAssignmentService_DeniesGrantForInactiveHumanAccountWithActiveActor")]
    [TestCase(true, true, true, TestName = "RoleAssignmentService_DeniesGrantForDeletedHumanAccountWithActiveActor")]
    [TestCase(false, false, false, TestName = "RoleAssignmentService_DeniesRevocationForInactiveHumanAccountWithActiveActor")]
    [TestCase(true, true, false, TestName = "RoleAssignmentService_DeniesRevocationForDeletedHumanAccountWithActiveActor")]
    public async Task RoleAssignmentService_UsesRealAuthorizationToDenyInactiveOrDeletedHumanAccount(
        bool isDeleted,
        bool isActive,
        bool grant)
    {
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var targetUserId = Guid.NewGuid();
        var assignmentId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        await using var context = CreateContext(tenantId);
        var suffix = Guid.NewGuid().ToString("N");
        context.Users.Add(new AuthUserEntity
        {
            UserId = actorId,
            Email = $"{suffix}.actor@example.test",
            PasswordHash = "integration-test-hash",
            IsActive = isActive,
            DeletedAtUtc = isDeleted ? now : null,
            Actor = new AuthActorEntity
            {
                ActorId = actorId,
                UserId = actorId,
                ActorType = AuthActorType.Human,
                Code = $"HUMAN_{suffix}",
                Name = "Active actor with unavailable account",
                IsActive = true
            }
        });
        context.Users.Add(new AuthUserEntity
        {
            UserId = targetUserId,
            Email = $"{suffix}.target@example.test",
            PasswordHash = "integration-test-hash"
        });
        context.TenantMemberships.AddRange(
            new AuthTenantMembershipEntity { UserId = actorId, TenantId = tenantId },
            new AuthTenantMembershipEntity { UserId = targetUserId, TenantId = tenantId });

        if (!grant)
        {
            context.RoleAssignments.Add(new AuthRoleAssignmentEntity
            {
                AssignmentId = assignmentId,
                UserId = targetUserId,
                TenantId = tenantId,
                RoleId = Guid.Parse("20000000-0000-0000-0000-000000000001"),
                AssignedByActorId = Guid.Parse("00000000-0000-0000-0000-000000000001"),
                AssignedAtUtc = now.AddMinutes(-5),
                AssignmentReason = "Original grant"
            });
        }

        await context.SaveChangesAsync();
        Assert.That(await context.Actors.AnyAsync(value => value.ActorId == actorId && value.IsActive), Is.True,
            "The actor must remain active so the real authorization service is responsible for denying the account.");

        var actorContext = new Mock<IAuthActorContext>(MockBehavior.Strict);
        actorContext.Setup(value => value.ActorId).Returns(actorId);
        var clock = new Mock<IClock>(MockBehavior.Strict);
        clock.Setup(value => value.UtcNow).Returns(now);
        var authorization = new AuthAuthorizationService(context, new TestTenantContext(tenantId), clock.Object);
        var service = new AuthRoleAssignmentService(
            context, new TestTenantContext(tenantId), clock.Object, actorContext.Object, authorization);

        await Assert.ThrowsAsync<AuthAuthorizationDeniedException>(async () =>
        {
            if (grant)
            {
                await service.AssignRoleAsync(
                    targetUserId,
                    tenantId,
                    Guid.Parse("20000000-0000-0000-0000-000000000001"),
                    reason: "Must be denied for unavailable HUMAN account");
            }
            else
            {
                await service.RevokeRoleAsync(assignmentId, "Must be denied for unavailable HUMAN account");
            }
        });

        if (grant)
        {
            Assert.That(await context.RoleAssignments.CountAsync(value => value.UserId == targetUserId), Is.Zero,
                "A denied grant must not persist an assignment.");
        }
        else
        {
            var persisted = await context.RoleAssignments.SingleAsync(value => value.AssignmentId == assignmentId);
            Assert.That(persisted.RevokedAtUtc, Is.Null);
            Assert.That(persisted.RevokedByActorId, Is.Null);
            Assert.That(persisted.AssignmentReason, Is.EqualTo("Original grant"));
        }
    }

    private static async Task<Guid> PersistServiceActorAsync(AuthDbContext context, bool isActive)
    {
        var actorId = Guid.NewGuid();
        var suffix = Guid.NewGuid().ToString("N");
        context.Actors.Add(new AuthActorEntity
        {
            ActorId = actorId,
            UserId = null,
            ActorType = AuthActorType.Service,
            Code = $"SERVICE_{suffix}",
            Name = "Integration service actor",
            IsActive = isActive
        });
        await context.SaveChangesAsync();
        return actorId;
    }

    private static async Task PersistHumanActorAsync(
        AuthDbContext context,
        Guid userId,
        bool isActive)
    {
        var suffix = Guid.NewGuid().ToString("N");
        context.Users.Add(new AuthUserEntity
        {
            UserId = userId,
            Email = $"{suffix}@example.test",
            PasswordHash = "integration-test-hash",
            Actor = new AuthActorEntity
            {
                ActorId = userId,
                UserId = userId,
                ActorType = AuthActorType.Human,
                Code = $"HUMAN_{suffix}",
                Name = "Integration human actor",
                IsActive = isActive
            }
        });
        await context.SaveChangesAsync();
    }

    private sealed class TestTenantContext(Guid tenantId) : ITenantContext
    {
        public Guid TenantId { get; } = tenantId;
    }
}
