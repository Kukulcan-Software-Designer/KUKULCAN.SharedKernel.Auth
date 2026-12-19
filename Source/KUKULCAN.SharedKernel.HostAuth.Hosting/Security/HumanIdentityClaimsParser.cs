using System.Security.Claims;

namespace KUKULCAN.SharedKernel.HostAuth.Hosting.Security;

/// <summary>
/// Contains the trusted identifiers parsed from the required HUMAN identity claims.
/// </summary>
/// <param name="UserId">The Auth user identifier from the subject claim.</param>
/// <param name="TenantId">The selected tenant identifier from the tenant claim.</param>
public sealed record HumanIdentityClaims(Guid UserId, Guid TenantId)
{
    /// <summary>The HUMAN actor identifier, derived exclusively from the Auth user identifier.</summary>
    public Guid ActorId => UserId;
}

/// <summary>
/// Parses the minimal HUMAN identity from a claims principal without consuming client-supplied
/// actor or authorization claims.
/// </summary>
public static class HumanIdentityClaimsParser
{
    /// <summary>The exact JWT subject claim name.</summary>
    public const string SubjectClaimType = "sub";

    /// <summary>The exact selected-tenant claim name.</summary>
    public const string TenantIdClaimType = "tenant_id";

    /// <summary>
    /// Attempts to parse exactly one canonical, non-empty GUID subject and tenant claim.
    /// </summary>
    /// <param name="principal">The principal produced by the host's token-validation pipeline.</param>
    /// <param name="identity">The parsed HUMAN identity when successful; otherwise null.</param>
    /// <returns>True only when both required claims occur exactly once and contain canonical GUIDs.</returns>
    public static bool TryParse(
        ClaimsPrincipal? principal,
        out HumanIdentityClaims? identity)
    {
        identity = null;

        if (principal is null)
        {
            return false;
        }

        var authenticatedIdentities = principal.Identities
            .Where(identity => identity.IsAuthenticated)
            .Take(2)
            .ToArray();

        if (authenticatedIdentities.Length != 1
            || !TryGetSingleCanonicalGuid(authenticatedIdentities[0], SubjectClaimType, out var userId)
            || !TryGetSingleCanonicalGuid(authenticatedIdentities[0], TenantIdClaimType, out var tenantId))
        {
            return false;
        }

        identity = new HumanIdentityClaims(userId, tenantId);
        return true;
    }

    private static bool TryGetSingleCanonicalGuid(
        ClaimsIdentity identity,
        string claimType,
        out Guid identifier)
    {
        identifier = Guid.Empty;

        var claims = identity.Claims
            .Where(claim => string.Equals(claim.Type, claimType, StringComparison.Ordinal))
            .Take(2)
            .ToArray();

        if (claims.Length != 1
            || !Guid.TryParseExact(claims[0].Value, "D", out var parsed)
            || parsed == Guid.Empty
            || !string.Equals(parsed.ToString("D"), claims[0].Value, StringComparison.Ordinal))
        {
            return false;
        }

        identifier = parsed;
        return true;
    }
}
