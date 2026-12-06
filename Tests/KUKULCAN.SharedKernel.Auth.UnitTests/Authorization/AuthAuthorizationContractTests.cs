using System.Reflection;
using FluentAssertions;
using NUnit.Framework;

namespace KUKULCAN.SharedKernel.Auth.UnitTests.Authorization;

[TestFixture]
public sealed class AuthAuthorizationContractTests
{
    private const string AuthorizationNamespace = "KUKULCAN.SharedKernel.Auth.Authorization";

    [Test]
    public void AuthorizationService_ExposesExplicitUserTenantModuleAndPermissionContract()
    {
        var assembly = Assembly.Load("KUKULCAN.SharedKernel.Auth");
        var serviceInterface = assembly.GetType(
            $"{AuthorizationNamespace}.IAuthAuthorizationService");

        serviceInterface.Should().NotBeNull();
        serviceInterface!.IsInterface.Should().BeTrue();

        var method = serviceInterface.GetMethod("IsAuthorizedAsync");

        method.Should().NotBeNull();
        method!.ReturnType.Should().Be(typeof(Task<bool>));

        var parameters = method.GetParameters();
        parameters.Select(parameter => parameter.ParameterType)
            .Should().Equal(
                typeof(Guid),
                typeof(Guid),
                typeof(string),
                typeof(string),
                typeof(CancellationToken));

        parameters.Select(parameter => parameter.Name)
            .Should().Equal(
                "userId",
                "tenantId",
                "moduleCode",
                "permissionCode",
                "cancellationToken");
    }

    [Test]
    public void AuthorizationServiceImplementation_UsesTheExistingAuthDbContext()
    {
        var assembly = Assembly.Load("KUKULCAN.SharedKernel.Auth");
        var serviceType = assembly.GetType(
            $"{AuthorizationNamespace}.AuthAuthorizationService");

        serviceType.Should().NotBeNull();
        serviceType!.GetInterfaces().Select(type => type.Name)
            .Should().Contain("IAuthAuthorizationService");

        var constructor = serviceType.GetConstructors().Should().ContainSingle().Subject;
        constructor.GetParameters().Select(parameter => parameter.ParameterType.Name)
            .Should().Contain("AuthDbContext")
            .And.Contain("ITenantContext")
            .And.Contain("IClock");
    }
}
