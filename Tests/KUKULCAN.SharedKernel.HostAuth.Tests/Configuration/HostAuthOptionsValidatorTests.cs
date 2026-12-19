using KUKULCAN.SharedKernel.HostAuth.Configuration;
using Microsoft.Extensions.Options;

namespace KUKULCAN.SharedKernel.HostAuth.Tests.Configuration;

[TestFixture]
public sealed class HostAuthOptionsValidatorTests
{
    private readonly HostAuthOptionsValidator _validator = new();

    [Test]
    public void Complete_product_scoped_configuration_is_valid()
    {
        var result = Validate(CreateValidOptions());

        result.Succeeded.Should().BeTrue();
        result.Failures.Should().BeNull();
    }

    [Test]
    public void Null_options_argument_is_rejected()
    {
        Action validate = () => _validator.Validate(Options.DefaultName, null!);

        validate.Should().Throw<ArgumentNullException>();
    }

    [Test]
    public void Null_nested_sections_are_reported_safely()
    {
        var options = CreateValidOptions();
        options.Product = null!;
        options.Jwt = null!;
        options.TenantCatalog = null!;
        options.RateLimiting = null!;
        options.Cors = null!;
        options.Diagnostics = null!;

        var result = Validate(options);

        result.Failed.Should().BeTrue();
        result.Failures.Should().Contain(message => message.Contains("Product.ProductId"));
        result.Failures.Should().Contain(message => message.Contains("Jwt.Issuer"));
        result.Failures.Should().Contain(message => message.Contains("RateLimiting.Provider"));
        result.Failures.Should().Contain(message => message.Contains("Cors.AllowedOrigins"));
        result.Failures.Should().Contain(message => message.Contains("Diagnostics.CorrelationHeaderName"));
    }

    [Test]
    public void Missing_mandatory_settings_are_reported_by_setting_name_only()
    {
        var options = new HostAuthOptions
        {
            Product = new(),
            Jwt = new(),
            TenantCatalog = new(),
            RateLimiting = new(),
            Cors = new(),
            Diagnostics = new()
        };

        var result = Validate(options);

        result.Failed.Should().BeTrue();
        var failures = result.Failures!.ToArray();
        failures.Should().Contain(message => message.Contains("Product.ProductId"));
        failures.Should().Contain(message => message.Contains("Jwt.Issuer"));
        failures.Should().Contain(message => message.Contains("Jwt.Audience"));
        failures.Should().Contain(message => message.Contains("Jwt.SigningKeyReference"));
        failures.Should().Contain(message => message.Contains("Jwt.KeyId"));
        failures.Should().Contain(message => message.Contains("Jwt.AllowedAlgorithms"));
        failures.Should().Contain(message => message.Contains("Jwt.MaximumLifetimeSeconds"));
        failures.Should().Contain(message => message.Contains("Jwt.ClockSkewSeconds"));
        failures.Should().Contain(message => message.Contains("RateLimiting.Provider"));
        failures.Should().Contain(message => message.Contains("RateLimiting.PermitLimit"));
        failures.Should().Contain(message => message.Contains("RateLimiting.WindowSeconds"));
        failures.Should().Contain(message => message.Contains("RateLimiting.IsDistributed"));
        failures.Should().Contain(message => message.Contains("RateLimiting.FailClosed"));
        failures.Should().Contain(message => message.Contains("Cors.AllowedOrigins"));
        failures.Should().Contain(message => message.Contains("Cors.AllowCredentials"));
        failures.Should().Contain(message => message.Contains("Diagnostics.CorrelationHeaderName"));
        failures.Should().Contain(message => message.Contains("Diagnostics.IncludeSensitiveDetails"));
        failures.Should().NotContain(message => message.Contains("atlas-production"));
        failures.Should().NotContain(message => message.Contains("private-key-material"));
    }

    [Test]
    public void Invalid_issuer_uri_is_rejected_without_echoing_its_value()
    {
        const string invalidIssuer = "not-a-valid-issuer-secret-marker";
        var options = CreateValidOptions();
        options.Jwt.Issuer = invalidIssuer;

        var result = Validate(options);

        result.Failed.Should().BeTrue();
        result.Failures.Should().ContainSingle(message =>
            message.Contains("Jwt.Issuer") && !message.Contains(invalidIssuer));
    }

    [Test]
    public void Blank_audience_is_rejected()
    {
        var options = CreateValidOptions();
        options.Jwt.Audience = "  ";

        Validate(options).Failures.Should().Contain(message => message.Contains("Jwt.Audience"));
    }

    [Test]
    public void Empty_or_duplicate_algorithm_allowlist_is_rejected()
    {
        var empty = CreateValidOptions();
        empty.Jwt.AllowedAlgorithms = [];

        var duplicate = CreateValidOptions();
        duplicate.Jwt.AllowedAlgorithms = ["algorithm-placeholder", "algorithm-placeholder"];
        var blank = CreateValidOptions();
        blank.Jwt.AllowedAlgorithms = [" "];
        var none = CreateValidOptions();
        none.Jwt.AllowedAlgorithms = ["none"];
        var malformed = CreateValidOptions();
        malformed.Jwt.AllowedAlgorithms = ["RS256,HS256"];

        Validate(empty).Failures.Should().Contain(message => message.Contains("Jwt.AllowedAlgorithms"));
        Validate(duplicate).Failures.Should().Contain(message => message.Contains("Jwt.AllowedAlgorithms"));
        Validate(blank).Failures.Should().Contain(message => message.Contains("Jwt.AllowedAlgorithms"));
        Validate(none).Failures.Should().Contain(message => message.Contains("Jwt.AllowedAlgorithms"));
        Validate(malformed).Failures.Should().Contain(message => message.Contains("Jwt.AllowedAlgorithms"));
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void Non_positive_maximum_token_lifetime_is_rejected(int lifetimeSeconds)
    {
        var options = CreateValidOptions();
        options.Jwt.MaximumLifetimeSeconds = lifetimeSeconds;

        Validate(options).Failures.Should().Contain(message =>
            message.Contains("Jwt.MaximumLifetimeSeconds"));
    }

    [Test]
    public void Negative_clock_skew_is_rejected()
    {
        var options = CreateValidOptions();
        options.Jwt.ClockSkewSeconds = -1;

        Validate(options).Failures.Should().Contain(message => message.Contains("Jwt.ClockSkewSeconds"));
    }

    [Test]
    public void Clock_skew_must_be_lower_than_the_maximum_token_lifetime()
    {
        var options = CreateValidOptions();
        options.Jwt.ClockSkewSeconds = options.Jwt.MaximumLifetimeSeconds;

        Validate(options).Failures.Should().Contain(message =>
            message.Contains("Jwt.ClockSkewSeconds"));
    }

    [TestCase("-----BEGIN PRIVATE KEY-----private-key-material")]
    [TestCase("raw-private-key-material")]
    [TestCase("https://example.test/keys/signing-key")]
    [TestCase("secret-store://user@host/key")]
    [TestCase("secret-store://host/key?access_token=secret-value")]
    [TestCase("secret-store://host/key#fragment")]
    [TestCase("javascript:alert(1)")]
    [TestCase("secret-store:key-without-authority")]
    public void Signing_key_reference_must_be_a_protected_reference_not_key_material(string reference)
    {
        var options = CreateValidOptions();
        options.Jwt.SigningKeyReference = reference;

        var result = Validate(options);

        result.Failed.Should().BeTrue();
        result.Failures.Should().Contain(message =>
            message.Contains("Jwt.SigningKeyReference") && !message.Contains(reference));
    }

    [Test]
    public void Tenant_catalog_cache_duration_cannot_be_negative()
    {
        var options = CreateValidOptions();
        options.TenantCatalog.CacheDurationSeconds = -1;

        Validate(options).Failures.Should().Contain(message =>
            message.Contains("TenantCatalog.CacheDurationSeconds"));
    }

    [Test]
    public void Rate_limiting_requires_a_named_provider_and_positive_boundaries()
    {
        var options = CreateValidOptions();
        options.RateLimiting.Provider = " ";
        options.RateLimiting.PermitLimit = 0;
        options.RateLimiting.WindowSeconds = -1;

        var failures = Validate(options).Failures!.ToArray();

        failures.Should().Contain(message => message.Contains("RateLimiting.Provider"));
        failures.Should().Contain(message => message.Contains("RateLimiting.PermitLimit"));
        failures.Should().Contain(message => message.Contains("RateLimiting.WindowSeconds"));
    }

    [Test]
    public void Rate_limiting_must_fail_closed()
    {
        var options = CreateValidOptions();
        options.RateLimiting.FailClosed = false;

        Validate(options).Failures.Should().Contain(message =>
            message.Contains("RateLimiting.FailClosed"));
    }

    [Test]
    public void Rate_limiting_must_use_distributed_coordination()
    {
        var options = CreateValidOptions();
        options.RateLimiting.IsDistributed = false;

        Validate(options).Failures.Should().Contain(message =>
            message.Contains("RateLimiting.IsDistributed"));
    }

    [Test]
    public void Cors_rejects_wildcard_origins_even_when_credentials_are_disabled()
    {
        var options = CreateValidOptions();
        options.Cors.AllowedOrigins = ["*"];
        options.Cors.AllowCredentials = false;

        Validate(options).Failures.Should().Contain(message => message.Contains("Cors.AllowedOrigins"));
    }

    [Test]
    public void Cors_rejects_wildcard_origin_with_credentials()
    {
        var options = CreateValidOptions();
        options.Cors.AllowedOrigins = ["*"];
        options.Cors.AllowCredentials = true;

        var failures = Validate(options).Failures!.ToArray();

        failures.Should().Contain(message => message.Contains("Cors.AllowedOrigins"));
        failures.Should().NotContain(message => message.Contains("*"));
    }

    [TestCase("https://client.example.test/api")]
    [TestCase("ftp://client.example.test")]
    [TestCase("https://user@client.example.test")]
    [TestCase("https://client.example.test?query=value")]
    [TestCase("https://client.example.test#fragment")]
    public void Cors_requires_explicit_http_origins_without_paths_or_uri_metadata(string origin)
    {
        var options = CreateValidOptions();
        options.Cors.AllowedOrigins = [origin];

        Validate(options).Failures.Should().Contain(message => message.Contains("Cors.AllowedOrigins"));
    }

    [Test]
    public void Cors_rejects_duplicate_origins()
    {
        var options = CreateValidOptions();
        options.Cors.AllowedOrigins =
        [
            "https://portal.atlas.example.test",
            "https://portal.atlas.example.test/"
        ];

        Validate(options).Failures.Should().Contain(message =>
            message.Contains("Cors.AllowedOrigins"));
    }

    [Test]
    public void Diagnostics_must_not_enable_sensitive_details()
    {
        var options = CreateValidOptions();
        options.Diagnostics.IncludeSensitiveDetails = true;

        Validate(options).Failures.Should().Contain(message =>
            message.Contains("Diagnostics.IncludeSensitiveDetails"));
    }

    [Test]
    public void Invalid_correlation_header_name_is_rejected()
    {
        var options = CreateValidOptions();
        options.Diagnostics.CorrelationHeaderName = "X-Correlation-ID: injected";

        Validate(options).Failures.Should().Contain(message =>
            message.Contains("Diagnostics.CorrelationHeaderName"));
    }

    private ValidateOptionsResult Validate(HostAuthOptions options) =>
        _validator.Validate(Options.DefaultName, options);

    private static HostAuthOptions CreateValidOptions() =>
        new()
        {
            Product = new()
            {
                ProductId = "atlas-erp"
            },
            Jwt = new()
            {
                Issuer = "https://auth.atlas.example.test",
                Audience = "atlas-api",
                SigningKeyReference = "secret-store://atlas/hostauth/signing-key",
                KeyId = "atlas-signing-key-2026-01",
                AllowedAlgorithms = ["algorithm-placeholder"],
                MaximumLifetimeSeconds = 900,
                ClockSkewSeconds = 30
            },
            TenantCatalog = new()
            {
                CacheDurationSeconds = 0
            },
            RateLimiting = new()
            {
                Provider = "distributed-provider-placeholder",
                PermitLimit = 10,
                WindowSeconds = 60,
                IsDistributed = true,
                FailClosed = true
            },
            Cors = new()
            {
                AllowedOrigins = ["https://portal.atlas.example.test"],
                AllowCredentials = false
            },
            Diagnostics = new()
            {
                CorrelationHeaderName = "X-Correlation-ID",
                IncludeSensitiveDetails = false
            }
        };
}
