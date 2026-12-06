using System.Reflection;
using FluentAssertions;
using NUnit.Framework;

namespace KUKULCAN.SharedKernel.Auth.UnitTests.Authorization;

[TestFixture]
public sealed class AuthCatalogAdministrationServiceContractTests
{
    private const string AuthorizationNamespace = "KUKULCAN.SharedKernel.Auth.Authorization";

    [Test]
    public void CatalogAdministrationService_ExposesCreateUpdateAndActivationOperations()
    {
        var assembly = Assembly.Load("KUKULCAN.SharedKernel.Auth");
        var contract = assembly.GetType($"{AuthorizationNamespace}.IAuthCatalogAdministrationService");
        var implementation = assembly.GetType($"{AuthorizationNamespace}.AuthCatalogAdministrationService");

        contract.Should().NotBeNull("catalog administration must have a public contract");
        implementation.Should().NotBeNull("catalog administration must have a concrete implementation");
        contract!.IsInterface.Should().BeTrue();
        implementation!.IsClass.Should().BeTrue();
        implementation.GetInterfaces().Should().Contain(contract);

        AssertOperation(contract, "CreateModuleAsync", typeof(Task<Guid>), typeof(string), typeof(string), typeof(string), typeof(CancellationToken));
        AssertOperation(contract, "UpdateModuleAsync", typeof(Task), typeof(Guid), typeof(string), typeof(string), typeof(string), typeof(CancellationToken));
        AssertOperation(contract, "SetModuleActiveAsync", typeof(Task), typeof(Guid), typeof(bool), typeof(CancellationToken));
        AssertOperation(contract, "CreatePermissionAsync", typeof(Task<Guid>), typeof(Guid), typeof(string), typeof(string), typeof(string), typeof(CancellationToken));
        AssertOperation(contract, "UpdatePermissionAsync", typeof(Task), typeof(Guid), typeof(string), typeof(string), typeof(string), typeof(CancellationToken));
        AssertOperation(contract, "SetPermissionActiveAsync", typeof(Task), typeof(Guid), typeof(bool), typeof(CancellationToken));
        AssertOperation(contract, "CreateRoleAsync", typeof(Task<Guid>), typeof(Guid), typeof(string), typeof(string), typeof(string), typeof(CancellationToken));
        AssertOperation(contract, "UpdateRoleAsync", typeof(Task), typeof(Guid), typeof(string), typeof(string), typeof(string), typeof(CancellationToken));
        AssertOperation(contract, "SetRoleActiveAsync", typeof(Task), typeof(Guid), typeof(bool), typeof(CancellationToken));
        AssertOperation(contract, "AddPermissionToRoleAsync", typeof(Task), typeof(Guid), typeof(Guid), typeof(CancellationToken));
        AssertOperation(contract, "RemovePermissionFromRoleAsync", typeof(Task), typeof(Guid), typeof(Guid), typeof(CancellationToken));
        AssertReadOperation(contract, "GetModulesAsync", "AuthModuleCatalogEntry", typeof(CancellationToken));
        AssertSingleReadOperation(contract, "GetModuleAsync", "AuthModuleCatalogEntry", typeof(Guid), typeof(CancellationToken));
        AssertReadOperation(contract, "GetPermissionsAsync", "AuthPermissionCatalogEntry", typeof(Guid), typeof(CancellationToken));
        AssertReadOperation(contract, "GetRolesAsync", "AuthBusinessRoleCatalogEntry", typeof(Guid), typeof(CancellationToken));
        AssertReadOperation(contract, "GetRolePermissionsAsync", "AuthPermissionCatalogEntry", typeof(Guid), typeof(CancellationToken));
    }

    [Test]
    public void CatalogAdministrationService_DoesNotExposePhysicalDeleteOperations()
    {
        var assembly = Assembly.Load("KUKULCAN.SharedKernel.Auth");
        var contract = assembly.GetType($"{AuthorizationNamespace}.IAuthCatalogAdministrationService");

        contract.Should().NotBeNull();
        contract!.GetMethods().Select(method => method.Name)
            .Should().NotContain(name => name.Contains("Delete", StringComparison.OrdinalIgnoreCase));
    }

    private static void AssertSingleReadOperation(Type contract, string name, string itemTypeName, params Type[] parameterTypes)
    {
        var method = contract.GetMethod(name);
        method.Should().NotBeNull($"{name} is part of the public catalog query contract");
        method!.ReturnType.IsGenericType.Should().BeTrue();
        method.ReturnType.GetGenericTypeDefinition().Should().Be(typeof(Task<>));
        method.ReturnType.GetGenericArguments()[0].Name.Should().Be(itemTypeName);
        method.GetParameters().Select(parameter => parameter.ParameterType).Should().Equal(parameterTypes);
    }

    private static void AssertReadOperation(Type contract, string name, string itemTypeName, params Type[] parameterTypes)
    {
        var method = contract.GetMethod(name);
        method.Should().NotBeNull($"{name} is part of the public catalog query contract");
        method!.ReturnType.IsGenericType.Should().BeTrue();
        method.ReturnType.GetGenericTypeDefinition().Should().Be(typeof(Task<>));
        var collectionType = method.ReturnType.GetGenericArguments()[0];
        collectionType.IsGenericType.Should().BeTrue();
        collectionType.GetGenericTypeDefinition().Should().Be(typeof(IReadOnlyList<>));
        collectionType.GetGenericArguments()[0].Name.Should().Be(itemTypeName);
        method.GetParameters().Select(parameter => parameter.ParameterType).Should().Equal(parameterTypes);
    }

    private static void AssertOperation(
        Type contract,
        string name,
        Type returnType,
        params Type[] parameterTypes)
    {
        var method = contract.GetMethod(name);
        method.Should().NotBeNull($"{name} is part of the public catalog administration contract");
        method!.ReturnType.Should().Be(returnType);
        method.GetParameters().Select(parameter => parameter.ParameterType)
            .Should().Equal(parameterTypes);
    }
}
