using KUKULCAN.SharedKernel.Abstractions;
using KUKULCAN.SharedKernel.Auth.Authorization;
using KUKULCAN.SharedKernel.Auth.Entities;
using KUKULCAN.SharedKernel.Auth.Persistence;
using KUKULCAN.SharedKernel.Database.Abstractions;
using KUKULCAN.SharedKernel.Database.Configuration;
using KUKULCAN.SharedKernel.DomainEvents.Abstractions;
using Microsoft.EntityFrameworkCore;
using Moq;
using NUnit.Framework;

namespace KUKULCAN.SharedKernel.Auth.SQLServer.Integration;

[TestFixture]
[NonParallelizable]
public sealed class AuthCatalogAdministrationIntegrationTests
{
    [Test]
    public async Task CatalogAdministration_ManagesModulesPermissionsRolesAndRelationships()
    {
        var tenantId = Guid.NewGuid();
        var serviceActorId = Guid.NewGuid();
        var suffix = CreateAsciiSuffix();
        var connectionBuilder = new System.Data.Common.DbConnectionStringBuilder { ConnectionString = SqlServerAuthenticationDatabase.ConnectionString };
        connectionBuilder["Initial Catalog"] = $"AuthCatalog_{Guid.NewGuid():N}";
        var connection = connectionBuilder.ConnectionString;
        var tenantContext = new TestTenantContext(tenantId);
        await using var context = new AuthDbContext(
            Microsoft.Extensions.Options.Options.Create(new KukulcanDatabaseOptions
            {
                Provider = DatabaseProvider.SqlServer,
                ConnectionString = connection
            }),
            tenantContext,
            new Mock<IClock>().Object,
            new Mock<IDomainEventDispatcher>().Object);

        await context.Database.MigrateAsync();
        context.Actors.Add(new AuthActorEntity
        {
            ActorId = serviceActorId,
            ActorType = AuthActorType.Service,
            Code = $"CATALOG.SERVICE_{suffix}",
            Name = "Catalog integration service",
            IsActive = true
        });
        await context.SaveChangesAsync();

        var actorContext = new Mock<IAuthActorContext>(MockBehavior.Strict);
        actorContext.Setup(value => value.ActorId).Returns(serviceActorId);
        var authorization = new Mock<IAuthAuthorizationService>(MockBehavior.Strict);
        var service = new AuthCatalogAdministrationService(context, tenantContext, actorContext.Object, authorization.Object);

        var moduleId = await service.CreateModuleAsync($"catalog_{suffix}", "Catalog module", " initial description ");
        var module = await context.Modules.SingleAsync(value => value.ModuleId == moduleId);
        Assert.That(module.Code, Is.EqualTo($"CATALOG_{suffix}"));
        Assert.That(module.Description, Is.EqualTo("initial description"));

        await service.UpdateModuleAsync(moduleId, $"catalog_updated_{suffix}", "Updated module", "updated description");
        await service.SetModuleActiveAsync(moduleId, false);
        module = await context.Modules.SingleAsync(value => value.ModuleId == moduleId);
        Assert.That(module.Code, Is.EqualTo($"CATALOG_UPDATED_{suffix}"));
        Assert.That(module.Name, Is.EqualTo("Updated module"));
        Assert.That(module.IsActive, Is.False);
        Assert.That((await service.GetModuleAsync(moduleId)).IsActive, Is.False);
        Assert.That((await service.GetModulesAsync()).Single(value => value.ModuleId == moduleId).IsActive, Is.False);
        await service.SetModuleActiveAsync(moduleId, true);

        var permissionId = await service.CreatePermissionAsync(moduleId, "read_access", "Read access");
        var roleId = await service.CreateRoleAsync(moduleId, "reader_role", "Reader role");
        await service.UpdatePermissionAsync(permissionId, "read_updated", "Read business data", "permission description");
        await service.UpdateRoleAsync(roleId, "reader_updated", "Business reader", "role description");
        await service.AddPermissionToRoleAsync(roleId, permissionId);
        Assert.That(await context.BusinessRolePermissions.CountAsync(value => value.RoleId == roleId), Is.EqualTo(1));
        var listedModules = await service.GetModulesAsync();
        Assert.That(listedModules.Any(value => value.ModuleId == moduleId), Is.True);
        var selectedModule = await service.GetModuleAsync(moduleId);
        Assert.That(selectedModule.Code, Is.EqualTo($"CATALOG_UPDATED_{suffix}"));
        var listedPermissions = await service.GetPermissionsAsync(moduleId);
        Assert.That(listedPermissions.Single(value => value.PermissionId == permissionId).Code, Is.EqualTo("READ_UPDATED"));
        var listedRoles = await service.GetRolesAsync(moduleId);
        Assert.That(listedRoles.Single(value => value.RoleId == roleId).Code, Is.EqualTo("READER_UPDATED"));
        var rolePermissions = await service.GetRolePermissionsAsync(roleId);
        Assert.That(rolePermissions.Single().PermissionId, Is.EqualTo(permissionId));
        await Assert.ThrowsAsync<AuthCatalogRelationshipAlreadyExistsException>(async () => await service.AddPermissionToRoleAsync(roleId, permissionId));

        await service.SetPermissionActiveAsync(permissionId, false);
        await service.SetRoleActiveAsync(roleId, false);
        Assert.That((await context.Permissions.SingleAsync(value => value.PermissionId == permissionId)).IsActive, Is.False);
        Assert.That((await context.BusinessRoles.SingleAsync(value => value.RoleId == roleId)).IsActive, Is.False);
        Assert.That((await service.GetPermissionsAsync(moduleId)).Single(value => value.PermissionId == permissionId).IsActive, Is.False);
        Assert.That((await service.GetRolesAsync(moduleId)).Single(value => value.RoleId == roleId).IsActive, Is.False);
        Assert.That((await service.GetRolePermissionsAsync(roleId)).Single().IsActive, Is.False);
        await service.SetPermissionActiveAsync(permissionId, true);
        await service.SetRoleActiveAsync(roleId, true);

        var otherModuleId = await service.CreateModuleAsync($"other_{suffix}", "Other module");
        var otherPermissionId = await service.CreatePermissionAsync(otherModuleId, "read_access", "Other read access");
        await Assert.ThrowsAsync<AuthCatalogModuleMismatchException>(async () => await service.AddPermissionToRoleAsync(roleId, otherPermissionId));

        await service.RemovePermissionFromRoleAsync(roleId, permissionId);
        Assert.That(await context.BusinessRolePermissions.AnyAsync(value => value.RoleId == roleId && value.PermissionId == permissionId), Is.False);
        await Assert.ThrowsAsync<AuthCatalogRelationshipUnavailableException>(async () => await service.RemovePermissionFromRoleAsync(roleId, permissionId));

        await Assert.ThrowsAsync<ArgumentException>(async () => await service.CreateModuleAsync("GESTIÓN", "Invalid code"));
        await Assert.ThrowsAsync<ArgumentException>(async () => await service.CreateModuleAsync("INVALID-CODE", "Invalid code"));
        await Assert.ThrowsAsync<ArgumentException>(async () => await service.CreateRoleAsync(Guid.Empty, "READER", "Reader"));
        await Assert.ThrowsAsync<ArgumentException>(async () => await service.CreateModuleAsync("VALID", " "));

        await Assert.ThrowsAsync<DbUpdateException>(async () => await service.CreateModuleAsync($"catalog_updated_{suffix}", "Duplicate module code"));
    }

    [Test]
    public async Task CatalogAdministration_RequiresThePermissionOfAnAuthenticatedHumanActor()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var suffix = CreateAsciiSuffix();
        var connectionBuilder = new System.Data.Common.DbConnectionStringBuilder { ConnectionString = SqlServerAuthenticationDatabase.ConnectionString };
        connectionBuilder["Initial Catalog"] = $"AuthCatalog_{Guid.NewGuid():N}";
        var connection = connectionBuilder.ConnectionString;
        var tenantContext = new TestTenantContext(tenantId);
        await using var context = new AuthDbContext(
            Microsoft.Extensions.Options.Options.Create(new KukulcanDatabaseOptions
            {
                Provider = DatabaseProvider.SqlServer,
                ConnectionString = connection
            }),
            tenantContext,
            new Mock<IClock>().Object,
            new Mock<IDomainEventDispatcher>().Object);

        await context.Database.MigrateAsync();
        context.Users.Add(new AuthUserEntity
        {
            UserId = userId,
            Email = $"{suffix.ToLowerInvariant()}@catalog.test",
            PasswordHash = "integration-test-hash"
        });
        context.TenantMemberships.Add(new AuthTenantMembershipEntity { UserId = userId, TenantId = tenantId });
        await context.SaveChangesAsync();
        var actorId = await context.Actors.Where(value => value.UserId == userId).Select(value => value.ActorId).SingleAsync();

        var actorContext = new Mock<IAuthActorContext>(MockBehavior.Strict);
        actorContext.Setup(value => value.ActorId).Returns(actorId);
        var authorization = new Mock<IAuthAuthorizationService>(MockBehavior.Strict);
        authorization.Setup(value => value.IsAuthorizedAsync(
                userId, tenantId, "AUTH", "AUTH.MODULE.MANAGE", It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        var service = new AuthCatalogAdministrationService(context, tenantContext, actorContext.Object, authorization.Object);

        await Assert.ThrowsAsync<AuthAuthorizationDeniedException>(async () => await service.CreateModuleAsync($"DENIED_{suffix}", "Denied module"));
        authorization.Verify(value => value.IsAuthorizedAsync(
            userId, tenantId, "AUTH", "AUTH.MODULE.MANAGE", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task CatalogAdministration_AllowsHumanActorWithAuthAdminRole()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var suffix = CreateAsciiSuffix();
        var connectionBuilder = new System.Data.Common.DbConnectionStringBuilder { ConnectionString = SqlServerAuthenticationDatabase.ConnectionString };
        connectionBuilder["Initial Catalog"] = $"AuthCatalogHuman_{Guid.NewGuid():N}";
        var connection = connectionBuilder.ConnectionString;
        var tenantContext = new TestTenantContext(tenantId);
        await using var context = new AuthDbContext(
            Microsoft.Extensions.Options.Options.Create(new KukulcanDatabaseOptions
            {
                Provider = DatabaseProvider.SqlServer,
                ConnectionString = connection
            }),
            tenantContext,
            new Mock<IClock>().Object,
            new Mock<IDomainEventDispatcher>().Object);
        await context.Database.MigrateAsync();

        context.Users.Add(new AuthUserEntity
        {
            UserId = userId,
            Email = $"{suffix.ToLowerInvariant()}@human-catalog.test",
            PasswordHash = "integration-test-hash"
        });
        context.TenantMemberships.Add(new AuthTenantMembershipEntity { UserId = userId, TenantId = tenantId });
        await context.SaveChangesAsync();
        var actorId = await context.Actors.Where(value => value.UserId == userId).Select(value => value.ActorId).SingleAsync();
        var systemActorId = Guid.Parse("00000000-0000-0000-0000-000000000001");
        context.RoleAssignments.Add(new AuthRoleAssignmentEntity
        {
            AssignmentId = Guid.NewGuid(),
            UserId = userId,
            TenantId = tenantId,
            RoleId = Guid.Parse("20000000-0000-0000-0000-000000000001"),
            AssignedByActorId = systemActorId,
            AssignedAtUtc = DateTimeOffset.UtcNow
        });
        await context.SaveChangesAsync();

        var actorContext = new Mock<IAuthActorContext>(MockBehavior.Strict);
        actorContext.Setup(value => value.ActorId).Returns(actorId);
        var authorization = new AuthAuthorizationService(context, tenantContext, new Mock<IClock>().Object);
        var service = new AuthCatalogAdministrationService(context, tenantContext, actorContext.Object, authorization);
        var moduleId = await service.CreateModuleAsync($"HUMAN_{suffix}", "Human-managed module");
        var permissionId = await service.CreatePermissionAsync(moduleId, "READ_DATA", "Read data");
        var roleId = await service.CreateRoleAsync(moduleId, "DATA_READER", "Data reader");
        await service.AddPermissionToRoleAsync(roleId, permissionId);
        Assert.That((await service.GetModulesAsync()).Any(value => value.ModuleId == moduleId), Is.True);
        Assert.That((await service.GetPermissionsAsync(moduleId)).Any(value => value.PermissionId == permissionId), Is.True);
        Assert.That((await service.GetRolesAsync(moduleId)).Any(value => value.RoleId == roleId), Is.True);
        Assert.That((await service.GetRolePermissionsAsync(roleId)).Any(value => value.PermissionId == permissionId), Is.True);

        Assert.That(await context.BusinessRolePermissions.AnyAsync(value => value.RoleId == roleId && value.PermissionId == permissionId), Is.True);
    }

    [Test]
    public async Task CatalogAdministration_RejectsInactiveAndSystemActors()
    {
        var tenantId = Guid.NewGuid();
        var inactiveActorId = Guid.NewGuid();
        var connectionBuilder = new System.Data.Common.DbConnectionStringBuilder { ConnectionString = SqlServerAuthenticationDatabase.ConnectionString };
        connectionBuilder["Initial Catalog"] = $"AuthCatalogActors_{Guid.NewGuid():N}";
        var connection = connectionBuilder.ConnectionString;
        var tenantContext = new TestTenantContext(tenantId);
        await using var context = new AuthDbContext(
            Microsoft.Extensions.Options.Options.Create(new KukulcanDatabaseOptions
            {
                Provider = DatabaseProvider.SqlServer,
                ConnectionString = connection
            }),
            tenantContext,
            new Mock<IClock>().Object,
            new Mock<IDomainEventDispatcher>().Object);
        await context.Database.MigrateAsync();
        context.Actors.Add(new AuthActorEntity
        {
            ActorId = inactiveActorId,
            ActorType = AuthActorType.Service,
            Code = $"INACTIVE.SERVICE_{CreateAsciiSuffix()}",
            Name = "Inactive service",
            IsActive = false
        });
        await context.SaveChangesAsync();

        var authorization = new Mock<IAuthAuthorizationService>(MockBehavior.Strict);
        var actorContext = new Mock<IAuthActorContext>(MockBehavior.Strict);
        var service = new AuthCatalogAdministrationService(context, tenantContext, actorContext.Object, authorization.Object);
        actorContext.Setup(value => value.ActorId).Returns(inactiveActorId);
        await Assert.ThrowsAsync<AuthActorUnavailableException>(async () => await service.CreateModuleAsync("INACTIVE_TEST", "Inactive test"));

        actorContext.Setup(value => value.ActorId).Returns(Guid.Parse("00000000-0000-0000-0000-000000000001"));
        await Assert.ThrowsAsync<AuthActorUnavailableException>(async () => await service.CreateModuleAsync("SYSTEM_TEST", "System test"));
    }

    private static string CreateAsciiSuffix()
    {
        var value = Guid.NewGuid().ToString("N").ToUpperInvariant();
        return new string(value.Select(character => character is >= '0' and <= '9'
            ? (char)('A' + character - '0')
            : character).ToArray());
    }

    private sealed class TestTenantContext(Guid tenantId) : ITenantContext
    {
        public Guid TenantId { get; } = tenantId;
    }
}
