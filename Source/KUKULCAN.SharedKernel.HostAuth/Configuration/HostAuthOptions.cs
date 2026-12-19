namespace KUKULCAN.SharedKernel.HostAuth.Configuration;

/// <summary>
/// Product-scoped configuration required by the HostAuth executable.
/// Secret values are deliberately excluded; sensitive material is addressed by reference.
/// </summary>
public sealed class HostAuthOptions
{
    public const string SectionName = "HostAuth";

    public HostAuthProductOptions Product { get; set; } = new();

    public HostAuthJwtOptions Jwt { get; set; } = new();

    public HostAuthTenantCatalogOptions TenantCatalog { get; set; } = new();

    public HostAuthRateLimitingOptions RateLimiting { get; set; } = new();

    public HostAuthCorsOptions Cors { get; set; } = new();

    public HostAuthDiagnosticsOptions Diagnostics { get; set; } = new();
}

public sealed class HostAuthProductOptions
{
    public string? ProductId { get; set; }
}

public sealed class HostAuthJwtOptions
{
    public string? Issuer { get; set; }

    public string? Audience { get; set; }

    /// <summary>Reference understood by the configured secret/key provider, never raw key material.</summary>
    public string? SigningKeyReference { get; set; }

    public string? KeyId { get; set; }

    /// <summary>Explicit algorithm allowlist; concrete algorithms are selected by each product deployment.</summary>
    public string[]? AllowedAlgorithms { get; set; }

    public int? MaximumLifetimeSeconds { get; set; }

    public int? ClockSkewSeconds { get; set; }
}

public sealed class HostAuthTenantCatalogOptions
{
    /// <summary>Zero disables catalog caching. A positive value is an explicit product-level cache duration.</summary>
    public int CacheDurationSeconds { get; set; }
}

public sealed class HostAuthRateLimitingOptions
{
    /// <summary>Identifier of the configured distributed rate-limit coordinator.</summary>
    public string? Provider { get; set; }

    public int? PermitLimit { get; set; }

    public int? WindowSeconds { get; set; }

    /// <summary>Must be explicitly true; in-memory-only coordination is not accepted.</summary>
    public bool? IsDistributed { get; set; }

    /// <summary>Must be explicitly enabled; security-sensitive rate limiting never falls back to allow.</summary>
    public bool? FailClosed { get; set; }
}

public sealed class HostAuthCorsOptions
{
    public string[]? AllowedOrigins { get; set; }

    public bool? AllowCredentials { get; set; }
}

public sealed class HostAuthDiagnosticsOptions
{
    public string? CorrelationHeaderName { get; set; }

    /// <summary>Must remain false so diagnostic output cannot expose sensitive request or security material.</summary>
    public bool? IncludeSensitiveDetails { get; set; }
}
