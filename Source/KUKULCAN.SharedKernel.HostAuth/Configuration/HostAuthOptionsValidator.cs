using Microsoft.Extensions.Options;

namespace KUKULCAN.SharedKernel.HostAuth.Configuration;

/// <summary>Validates product-scoped HostAuth configuration without echoing configured values.</summary>
public sealed class HostAuthOptionsValidator : IValidateOptions<HostAuthOptions>
{
    public ValidateOptionsResult Validate(string? name, HostAuthOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var failures = new List<string>();

        ValidateProduct(options.Product, failures);
        ValidateJwt(options.Jwt, failures);
        ValidateTenantCatalog(options.TenantCatalog, failures);
        ValidateRateLimiting(options.RateLimiting, failures);
        ValidateCors(options.Cors, failures);
        ValidateDiagnostics(options.Diagnostics, failures);

        return failures.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }

    private static void ValidateProduct(
        HostAuthProductOptions? product,
        ICollection<string> failures)
    {
        if (string.IsNullOrWhiteSpace(product?.ProductId))
        {
            AddFailure(failures, "Product.ProductId", "is required.");
        }
    }

    private static void ValidateJwt(
        HostAuthJwtOptions? jwt,
        ICollection<string> failures)
    {
        if (!Uri.TryCreate(jwt?.Issuer, UriKind.Absolute, out _))
        {
            AddFailure(failures, "Jwt.Issuer", "must be an absolute URI.");
        }

        if (string.IsNullOrWhiteSpace(jwt?.Audience))
        {
            AddFailure(failures, "Jwt.Audience", "is required.");
        }

        if (!IsProtectedKeyReference(jwt?.SigningKeyReference))
        {
            AddFailure(failures, "Jwt.SigningKeyReference", "must identify protected key material without containing the key.");
        }

        if (string.IsNullOrWhiteSpace(jwt?.KeyId))
        {
            AddFailure(failures, "Jwt.KeyId", "is required.");
        }

        var algorithms = jwt?.AllowedAlgorithms;
        if (algorithms is null ||
            algorithms.Length == 0 ||
            algorithms.Any(algorithm => !IsValidAlgorithmIdentifier(algorithm)) ||
            algorithms.Distinct(StringComparer.OrdinalIgnoreCase).Count() != algorithms.Length)
        {
            AddFailure(failures, "Jwt.AllowedAlgorithms", "must be a non-empty list of unique, explicit algorithm identifiers.");
        }

        if (jwt?.MaximumLifetimeSeconds is null or <= 0)
        {
            AddFailure(failures, "Jwt.MaximumLifetimeSeconds", "must be explicitly configured as a positive value.");
        }

        if (jwt?.ClockSkewSeconds is null or < 0)
        {
            AddFailure(failures, "Jwt.ClockSkewSeconds", "must be explicitly configured as a non-negative value.");
        }
        else if (jwt.MaximumLifetimeSeconds is > 0 &&
                 jwt.ClockSkewSeconds >= jwt.MaximumLifetimeSeconds)
        {
            AddFailure(failures, "Jwt.ClockSkewSeconds", "must be lower than the maximum token lifetime.");
        }
    }

    private static void ValidateTenantCatalog(
        HostAuthTenantCatalogOptions? tenantCatalog,
        ICollection<string> failures)
    {
        if (tenantCatalog is not null && tenantCatalog.CacheDurationSeconds < 0)
        {
            AddFailure(failures, "TenantCatalog.CacheDurationSeconds", "must be zero or a positive value.");
        }
    }

    private static void ValidateRateLimiting(
        HostAuthRateLimitingOptions? rateLimiting,
        ICollection<string> failures)
    {
        if (string.IsNullOrWhiteSpace(rateLimiting?.Provider))
        {
            AddFailure(failures, "RateLimiting.Provider", "must identify a distributed rate-limit coordinator.");
        }

        if (rateLimiting?.PermitLimit is null or <= 0)
        {
            AddFailure(failures, "RateLimiting.PermitLimit", "must be explicitly configured as a positive value.");
        }

        if (rateLimiting?.WindowSeconds is null or <= 0)
        {
            AddFailure(failures, "RateLimiting.WindowSeconds", "must be explicitly configured as a positive value.");
        }

        if (rateLimiting?.IsDistributed is not true)
        {
            AddFailure(failures, "RateLimiting.IsDistributed", "must be explicitly enabled.");
        }

        if (rateLimiting?.FailClosed is not true)
        {
            AddFailure(failures, "RateLimiting.FailClosed", "must be explicitly enabled.");
        }
    }

    private static void ValidateCors(
        HostAuthCorsOptions? cors,
        ICollection<string> failures)
    {
        var origins = cors?.AllowedOrigins;
        if (origins is null ||
            origins.Length == 0 ||
            origins.Any(origin => !IsAllowedOrigin(origin)) ||
            origins.Select(origin => origin?.TrimEnd('/'))
                .Distinct(StringComparer.OrdinalIgnoreCase).Count() != origins.Length)
        {
            AddFailure(failures, "Cors.AllowedOrigins", "must contain unique, explicit absolute origins without paths or wildcards.");
        }

        if (cors?.AllowCredentials is null)
        {
            AddFailure(failures, "Cors.AllowCredentials", "must be explicitly configured.");
        }
    }

    private static void ValidateDiagnostics(
        HostAuthDiagnosticsOptions? diagnostics,
        ICollection<string> failures)
    {
        if (!IsValidHeaderName(diagnostics?.CorrelationHeaderName))
        {
            AddFailure(failures, "Diagnostics.CorrelationHeaderName", "must be a valid HTTP header name.");
        }

        if (diagnostics?.IncludeSensitiveDetails is not false)
        {
            AddFailure(failures, "Diagnostics.IncludeSensitiveDetails", "must be explicitly disabled.");
        }
    }

    private static bool IsValidAlgorithmIdentifier(string? value) =>
        !string.IsNullOrWhiteSpace(value) &&
        !string.Equals(value, "none", StringComparison.OrdinalIgnoreCase) &&
        value.All(character =>
            char.IsAsciiLetterOrDigit(character) ||
            character is '-' or '_');

    private static bool IsAllowedOrigin(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) ||
            value.Contains('*') ||
            !Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp) ||
            !string.IsNullOrEmpty(uri.UserInfo) ||
            !string.IsNullOrEmpty(uri.Query) ||
            !string.IsNullOrEmpty(uri.Fragment))
        {
            return false;
        }

        return uri.AbsolutePath == "/" &&
               string.Equals(
                   value.TrimEnd('/'),
                   uri.GetLeftPart(UriPartial.Authority),
                   StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsValidHeaderName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        return value.All(character =>
            char.IsAsciiLetterOrDigit(character) ||
            character is '!' or '#' or '$' or '%' or '&' or '\'' or '*' or '+' or '-' or '.' or '^' or '_' or '`' or '|' or '~');
    }

    private static bool IsProtectedKeyReference(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) ||
            value.Contains("-----BEGIN", StringComparison.OrdinalIgnoreCase) ||
            !Uri.TryCreate(value, UriKind.Absolute, out var reference) ||
            !string.IsNullOrEmpty(reference.UserInfo) ||
            !string.IsNullOrEmpty(reference.Query) ||
            !string.IsNullOrEmpty(reference.Fragment))
        {
            return false;
        }

        return !string.IsNullOrWhiteSpace(reference.Host) &&
               reference.AbsolutePath != "/" &&
               reference.Scheme is not "http" and not "https" and not "file" and not "data";
    }

    private static void AddFailure(
        ICollection<string> failures,
        string settingName,
        string reason) =>
        failures.Add($"HostAuth:{settingName} {reason}");
}
