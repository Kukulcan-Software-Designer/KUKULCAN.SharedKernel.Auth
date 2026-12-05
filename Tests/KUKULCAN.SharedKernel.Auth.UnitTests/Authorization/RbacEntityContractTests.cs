using System.Reflection;
using FluentAssertions;
using NUnit.Framework;

namespace KUKULCAN.SharedKernel.Auth.UnitTests.Authorization;

[TestFixture]
public sealed class RbacEntityContractTests
{
    private const string EntitiesNamespace = "KUKULCAN.SharedKernel.Auth.Entities";

    [TestCase("AuthModuleEntity", nameof(Guid), "ModuleId")]
    [TestCase("AuthPermissionEntity", nameof(Guid), "PermissionId")]
    [TestCase("AuthBusinessRoleEntity", nameof(Guid), "RoleId")]
    [TestCase("AuthRoleAssignmentEntity", nameof(Guid), "AssignmentId")]
    [TestCase("AuthActorEntity", nameof(Guid), "ActorId")]
    public void RbacEntity_ExposesGuidPrimaryIdentifier(
        string entityName,
        string expectedIdentifierType,
        string identifierProperty)
    {
        var entityType = GetEntityType(entityName);

        entityType.Should().NotBeNull($"'{entityName}' must be part of the RBAC model");
        entityType!.GetProperty(identifierProperty)?.PropertyType
            .Should().Be(typeof(Guid), $"{identifierProperty} is a public stable identifier");
    }

    [Test]
    public void RoleAssignment_ExposesTenantScopedAssignmentAndImmutableAuditFields()
    {
        var entityType = GetEntityType("AuthRoleAssignmentEntity");

        entityType.Should().NotBeNull();
        AssertPropertyType(entityType!, "UserId", typeof(Guid));
        AssertPropertyType(entityType!, "TenantId", typeof(Guid));
        AssertPropertyType(entityType!, "RoleId", typeof(Guid));
        AssertPropertyType(entityType!, "AssignedByActorId", typeof(Guid));
        AssertPropertyType(entityType!, "AssignedAtUtc", typeof(DateTimeOffset));
        AssertPropertyType(entityType!, "AssignmentReason", typeof(string));
        AssertPropertyType(entityType!, "ExpiresAtUtc", typeof(DateTimeOffset?));
        AssertPropertyType(entityType!, "RevokedByActorId", typeof(Guid?));
        AssertPropertyType(entityType!, "RevokedAtUtc", typeof(DateTimeOffset?));
        AssertPropertyType(entityType!, "RevocationReason", typeof(string));
    }

    [Test]
    public void Actor_RepresentsHumanServiceAndSystemIdentities()
    {
        var actorType = GetEntityType("AuthActorEntity");
        var actorKind = GetEntityType("AuthActorType");

        actorType.Should().NotBeNull();
        actorKind.Should().NotBeNull();
        actorKind!.IsEnum.Should().BeTrue();

        Enum.GetNames(actorKind).Should().BeEquivalentTo("Human", "Service", "System");
        AssertPropertyType(actorType!, "ActorId", typeof(Guid));
        AssertPropertyType(actorType!, "ActorType", actorKind);
        AssertPropertyType(actorType!, "UserId", typeof(Guid?));
        AssertPropertyType(actorType!, "Code", typeof(string));
        AssertPropertyType(actorType!, "IsActive", typeof(bool));
    }

    [Test]
    public void ModulePermissionAndRole_ExposeActivationStateAndModuleOwnership()
    {
        var moduleType = GetEntityType("AuthModuleEntity");
        var permissionType = GetEntityType("AuthPermissionEntity");
        var roleType = GetEntityType("AuthBusinessRoleEntity");

        moduleType.Should().NotBeNull();
        permissionType.Should().NotBeNull();
        roleType.Should().NotBeNull();

        AssertPropertyType(moduleType!, "Code", typeof(string));
        AssertPropertyType(moduleType!, "IsActive", typeof(bool));
        AssertPropertyType(permissionType!, "ModuleId", typeof(Guid));
        AssertPropertyType(permissionType!, "Code", typeof(string));
        AssertPropertyType(permissionType!, "IsActive", typeof(bool));
        AssertPropertyType(roleType!, "ModuleId", typeof(Guid));
        AssertPropertyType(roleType!, "Code", typeof(string));
        AssertPropertyType(roleType!, "IsActive", typeof(bool));
    }

    private static Type? GetEntityType(string name)
        => Assembly.Load("KUKULCAN.SharedKernel.Auth")
            .GetType($"{EntitiesNamespace}.{name}");

    private static void AssertPropertyType(Type entityType, string propertyName, Type expectedType)
    {
        var property = entityType.GetProperty(
            propertyName,
            BindingFlags.Public | BindingFlags.Instance);

        property.Should().NotBeNull($"{entityType.Name}.{propertyName} must be public");
        property!.PropertyType.Should().Be(expectedType);
    }
}
