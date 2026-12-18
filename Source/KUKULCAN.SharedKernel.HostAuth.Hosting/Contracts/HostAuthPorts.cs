namespace KUKULCAN.SharedKernel.HostAuth.Hosting.Contracts;

/// <summary>
/// Provides the authoritative tenant catalog to HostAuth.Hosting without coupling it
/// to a product-specific tenant persistence model.
/// </summary>
public interface IHostAuthTenantCatalog
{
    /// <summary>Returns every tenant currently considered to exist in the authoritative catalog.</summary>
    Task<IReadOnlyList<HostAuthTenantDescriptor>> GetAllAsync(
        CancellationToken cancellationToken = default);

    /// <summary>Rechecks whether the selected tenant currently exists in the authoritative catalog.</summary>
    Task<HostAuthTenantDescriptor?> GetByIdAsync(
        Guid tenantId,
        CancellationToken cancellationToken = default);
}

/// <summary>Contains the minimal tenant information exposed to the authentication flow.</summary>
/// <param name="TenantId">The stable tenant identifier.</param>
/// <param name="DisplayName">The safe, human-readable tenant name.</param>
public sealed record HostAuthTenantDescriptor(
    Guid TenantId,
    string DisplayName);

/// <summary>
/// Issues a token for a previously authenticated HUMAN user and the exact selected tenant.
/// </summary>
public interface IHostAuthTokenIssuer
{
    /// <summary>Issues a HUMAN access token bound to the supplied user and tenant identifiers.</summary>
    Task<IssuedHostAuthToken> IssueHumanAsync(
        Guid userId,
        Guid tenantId,
        CancellationToken cancellationToken = default);
}

/// <summary>Represents an access token and its expiration instant.</summary>
/// <param name="AccessToken">The serialized bearer access token.</param>
/// <param name="ExpiresAtUtc">The token expiration instant in UTC.</param>
public sealed record IssuedHostAuthToken(
    string AccessToken,
    DateTimeOffset ExpiresAtUtc);
