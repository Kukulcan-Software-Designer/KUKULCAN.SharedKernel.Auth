using System.Reflection;
using KUKULCAN.SharedKernel.Auth.Authentication.Local;
using KUKULCAN.SharedKernel.Auth.Authorization;
using KUKULCAN.SharedKernel.HostAuth.Hosting.Contracts;

namespace KUKULCAN.SharedKernel.HostAuth.Hosting.Tests.Contracts;

[TestFixture]
public sealed class HostAuthPortContractTests
{
    [Test]
    public void Tenant_catalog_must_expose_all_tenants_and_lookup_by_identifier()
    {
        var allTenants = typeof(IHostAuthTenantCatalog).GetMethod(nameof(IHostAuthTenantCatalog.GetAllAsync));
        var tenantById = typeof(IHostAuthTenantCatalog).GetMethod(nameof(IHostAuthTenantCatalog.GetByIdAsync));

        allTenants.Should().NotBeNull();
        allTenants!.ReturnType.Should().Be(typeof(Task<IReadOnlyList<HostAuthTenantDescriptor>>));
        allTenants.GetParameters().Should().ContainSingle()
            .Which.ParameterType.Should().Be(typeof(CancellationToken));
        AssertOptionalCancellationToken(allTenants.GetParameters()[0]);

        tenantById.Should().NotBeNull();
        tenantById!.ReturnType.Should().Be(typeof(Task<HostAuthTenantDescriptor?>));
        tenantById.GetParameters().Should().HaveCount(2);
        tenantById.GetParameters()[0].ParameterType.Should().Be(typeof(Guid));
        tenantById.GetParameters()[1].ParameterType.Should().Be(typeof(CancellationToken));
        tenantById.GetParameters().Select(parameter => parameter.Name)
            .Should().Equal("tenantId", "cancellationToken");
        AssertOptionalCancellationToken(tenantById.GetParameters()[1]);
    }

    [Test]
    public void Tenant_descriptor_must_expose_only_the_stable_identifier_and_display_name()
    {
        var properties = typeof(HostAuthTenantDescriptor)
            .GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .OrderBy(property => property.Name)
            .Select(property => (property.Name, property.PropertyType))
            .ToArray();

        properties.Should().Equal(
            (nameof(HostAuthTenantDescriptor.DisplayName), typeof(string)),
            (nameof(HostAuthTenantDescriptor.TenantId), typeof(Guid)));

        var tenantId = Guid.Parse("d8d1b4e1-4e39-4a43-92a1-6f9c2c1e1001");
        var descriptor = new HostAuthTenantDescriptor(tenantId, "Tenant Alpha");

        descriptor.TenantId.Should().Be(tenantId);
        descriptor.DisplayName.Should().Be("Tenant Alpha");
    }

    [Test]
    public void Token_issuer_must_issue_only_the_human_user_and_selected_tenant_context()
    {
        var issueHuman = typeof(IHostAuthTokenIssuer)
            .GetMethod(nameof(IHostAuthTokenIssuer.IssueHumanAsync));

        issueHuman.Should().NotBeNull();
        issueHuman!.ReturnType.Should().Be(typeof(Task<IssuedHostAuthToken>));
        issueHuman.GetParameters().Select(parameter => parameter.ParameterType)
            .Should().Equal(typeof(Guid), typeof(Guid), typeof(CancellationToken));
        issueHuman.GetParameters().Select(parameter => parameter.Name)
            .Should().Equal("userId", "tenantId", "cancellationToken");
        AssertOptionalCancellationToken(issueHuman.GetParameters()[2]);
    }

    [Test]
    public void Issued_token_must_return_bearer_value_and_utc_expiration()
    {
        typeof(IssuedHostAuthToken).GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .OrderBy(property => property.Name)
            .Select(property => (property.Name, property.PropertyType))
            .Should().Equal(
                (nameof(IssuedHostAuthToken.AccessToken), typeof(string)),
                (nameof(IssuedHostAuthToken.ExpiresAtUtc), typeof(DateTimeOffset)));

        var expiresAtUtc = new DateTimeOffset(2030, 1, 2, 3, 4, 5, TimeSpan.Zero);
        var issuedToken = new IssuedHostAuthToken("serialized-token", expiresAtUtc);

        issuedToken.AccessToken.Should().Be("serialized-token");
        issuedToken.ExpiresAtUtc.Should().Be(expiresAtUtc);
    }

    [Test]
    public void HostAuth_must_consume_the_existing_auth_local_authentication_contract()
    {
        var authenticate = typeof(LocalAuthenticationService)
            .GetMethod(nameof(LocalAuthenticationService.AuthenticateAsync));

        authenticate.Should().NotBeNull();
        authenticate!.ReturnType.GetGenericTypeDefinition().Should().Be(typeof(Task<>));
        authenticate.ReturnType.GenericTypeArguments.Should().ContainSingle()
            .Which.Name.Should().Be("Result`1");
        authenticate.ReturnType.GenericTypeArguments[0].GenericTypeArguments
            .Should().ContainSingle().Which.Should().Be(typeof(AuthenticatedUser));
        authenticate.GetParameters().Select(parameter => parameter.ParameterType)
            .Should().Equal(typeof(LocalAuthenticationRequest), typeof(CancellationToken));
        AssertOptionalCancellationToken(authenticate.GetParameters()[1]);
    }

    [Test]
    public void HostAuth_must_consume_persisted_human_context_and_permission_authorization()
    {
        var humanContext = typeof(IAuthAuthorizationService)
            .GetMethod(nameof(IAuthAuthorizationService.IsHumanContextValidAsync));
        var permission = typeof(IAuthAuthorizationService)
            .GetMethod(nameof(IAuthAuthorizationService.IsAuthorizedAsync));

        humanContext.Should().NotBeNull();
        humanContext!.ReturnType.Should().Be(typeof(Task<bool>));
        humanContext.GetParameters().Select(parameter => parameter.ParameterType)
            .Should().Equal(typeof(Guid), typeof(Guid), typeof(CancellationToken));
        AssertOptionalCancellationToken(humanContext.GetParameters()[2]);

        permission.Should().NotBeNull();
        permission!.ReturnType.Should().Be(typeof(Task<bool>));
        permission.GetParameters().Select(parameter => parameter.ParameterType)
            .Should().Equal(
                typeof(Guid), typeof(Guid), typeof(string), typeof(string), typeof(CancellationToken));
        AssertOptionalCancellationToken(permission.GetParameters()[4]);
    }

    [Test]
    public void Human_actor_contract_must_remain_owned_by_auth()
    {
        var actorId = typeof(IAuthActorContext).GetProperty(nameof(IAuthActorContext.ActorId));

        actorId.Should().NotBeNull();
        actorId!.PropertyType.Should().Be(typeof(Guid));
    }

    private static void AssertOptionalCancellationToken(ParameterInfo parameter)
    {
        parameter.IsOptional.Should().BeTrue();
        parameter.HasDefaultValue.Should().BeTrue();
        parameter.ParameterType.Should().Be(typeof(CancellationToken));
    }
}
