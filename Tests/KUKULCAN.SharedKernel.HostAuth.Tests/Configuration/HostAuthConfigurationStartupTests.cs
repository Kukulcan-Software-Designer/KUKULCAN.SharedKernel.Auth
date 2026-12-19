using KUKULCAN.SharedKernel.HostAuth.Tests.Infrastructure;

namespace KUKULCAN.SharedKernel.HostAuth.Tests.Configuration;

[TestFixture]
public sealed class HostAuthConfigurationStartupTests
{
    [TestCase("HostAuth:Jwt:Issuer", "invalid-issuer-secret-marker")]
    [TestCase("HostAuth:Jwt:SigningKeyReference", "raw-private-key-secret-marker")]
    public void Invalid_security_configuration_fails_startup_without_echoing_values(
        string settingName,
        string invalidValue)
    {
        using var factory = new HostAuthTestWebApplicationFactory(
            new Dictionary<string, string?>
            {
                [settingName] = invalidValue
            });

        Action startHost = () => factory.CreateClient();

        var exception = startHost.Should().Throw<Exception>().Which;

        exception.ToString().Should().Contain("HostAuth");
        exception.ToString().Should().NotContain(invalidValue);
    }

    [Test]
    public void Missing_mandatory_configuration_fails_startup()
    {
        using var factory = new HostAuthTestWebApplicationFactory(
            new Dictionary<string, string?>
            {
                ["HostAuth:Jwt:Audience"] = null
            });

        Action startHost = () => factory.CreateClient();

        startHost.Should().Throw<Exception>()
            .Which.ToString().Should().Contain("HostAuth:Jwt.Audience");
    }
}
