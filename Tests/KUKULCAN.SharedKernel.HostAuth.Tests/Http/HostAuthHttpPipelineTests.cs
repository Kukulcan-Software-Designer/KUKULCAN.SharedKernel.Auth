using System.Net;
using System.Security.Cryptography;
using System.Text;
using KUKULCAN.SharedKernel.Auth.Authorization;
using KUKULCAN.SharedKernel.Database.Abstractions;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using KUKULCAN.SharedKernel.HostAuth.Tests.Infrastructure;

namespace KUKULCAN.SharedKernel.HostAuth.Tests.Http;

[TestFixture]
public sealed class HostAuthHttpPipelineTests
{
    [Test]
    public async Task Host_pipeline_runs_in_memory_without_binding_a_production_port()
    {
        using var factory = new HostAuthTestWebApplicationFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        factory.Server.Should().BeOfType<TestServer>();
        client.BaseAddress.Should().NotBeNull();
    }

    [Test]
    public void Test_host_uses_isolated_identity_tenant_and_ephemeral_signing_material()
    {
        using var factory = new HostAuthTestWebApplicationFactory();

        var identity = factory.Services.GetRequiredService<HostAuthTestIdentityFixture>();
        identity.UserIdValue.Should().Be(HostAuthTestIdentityFixture.UserId);
        identity.TenantIdValue.Should().Be(HostAuthTestIdentityFixture.TenantId);
        identity.Email.Should().EndWith("@hostauth.invalid");

        using var scope = factory.Services.CreateScope();
        var tenantContext = scope.ServiceProvider.GetRequiredService<ITenantContext>();
        var actorContext = scope.ServiceProvider.GetRequiredService<IAuthActorContext>();

        tenantContext.Should().BeOfType<TestTenantContext>();
        tenantContext.TenantId.Should().Be(identity.TenantIdValue);
        actorContext.Should().BeOfType<TestActorContext>();
        actorContext.ActorId.Should().Be(identity.UserIdValue);

        var signingMaterial = factory.Services.GetRequiredService<EphemeralSigningMaterial>();
        signingMaterial.Key.KeySize.Should().BeGreaterThanOrEqualTo(2048);
        var payload = Encoding.UTF8.GetBytes("HostAuth test-only signing fixture");
        var signature = signingMaterial.Key.SignData(
            payload,
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pss);

        signingMaterial.Key.VerifyData(
            payload,
            signature,
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pss).Should().BeTrue();
    }

    [Test]
    public void Test_host_uses_controlled_time_and_does_not_load_production_secrets()
    {
        using var factory = new HostAuthTestWebApplicationFactory();

        factory.Services.GetRequiredService<TimeProvider>().GetUtcNow()
            .Should().Be(HostAuthTestIdentityFixture.FixedUtcNow);

        var configuration = factory.Services.GetRequiredService<IConfiguration>();
        configuration["ConnectionStrings:Default"].Should().BeNull();
        configuration["Jwt:SigningKey"].Should().BeNull();
        configuration["Authentication:SigningKey"].Should().BeNull();
    }

    [Test]
    public void Tenant_and_actor_contexts_are_scoped_per_request()
    {
        using var factory = new HostAuthTestWebApplicationFactory();
        using var firstScope = factory.Services.CreateScope();
        using var secondScope = factory.Services.CreateScope();

        var firstTenant = firstScope.ServiceProvider.GetRequiredService<ITenantContext>();
        var secondTenant = secondScope.ServiceProvider.GetRequiredService<ITenantContext>();
        var firstActor = firstScope.ServiceProvider.GetRequiredService<IAuthActorContext>();
        var secondActor = secondScope.ServiceProvider.GetRequiredService<IAuthActorContext>();

        firstTenant.Should().NotBeSameAs(secondTenant);
        firstActor.Should().NotBeSameAs(secondActor);
        firstTenant.TenantId.Should().Be(secondTenant.TenantId);
        firstActor.ActorId.Should().Be(secondActor.ActorId);
    }
}
