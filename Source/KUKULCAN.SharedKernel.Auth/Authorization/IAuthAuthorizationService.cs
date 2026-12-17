namespace KUKULCAN.SharedKernel.Auth.Authorization;

/// <summary>Evaluates current persisted authorization for a user in a tenant.</summary>
public interface IAuthAuthorizationService
{
    /// <summary>Determines whether a user currently has a permission in a module.</summary>
    /// <param name="userId">The authenticated internal user identifier.</param>
    /// <param name="tenantId">The authenticated active tenant identifier.</param>
    /// <param name="moduleCode">The module code.</param>
    /// <param name="permissionCode">The permission code.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True when at least one active, non-revoked, non-expired role grants the permission.</returns>
    Task<bool> IsAuthorizedAsync(
        Guid userId,
        Guid tenantId,
        string moduleCode,
        string permissionCode,
        CancellationToken cancellationToken = default);

    /// <summary>Determines whether a HUMAN user and tenant still form a valid authenticated context.</summary>
    /// <param name="userId">The authenticated internal user identifier.</param>
    /// <param name="tenantId">The authenticated active tenant identifier.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True when the active HUMAN user has an active membership in the trusted tenant context.</returns>
    Task<bool> IsHumanContextValidAsync(
        Guid userId,
        Guid tenantId,
        CancellationToken cancellationToken = default);
}
