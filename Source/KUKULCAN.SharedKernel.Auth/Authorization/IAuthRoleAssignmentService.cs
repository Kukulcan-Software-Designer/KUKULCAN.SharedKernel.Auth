namespace KUKULCAN.SharedKernel.Auth.Authorization;

/// <summary>Provides audited tenant-scoped role grant and revocation operations.</summary>
public interface IAuthRoleAssignmentService
{
    /// <summary>Lists the complete role-assignment history for a user in the authenticated tenant.</summary>
    /// <param name="userId">The target user's internal identifier.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>All current and historical assignments, ordered by assignment time descending.</returns>
    Task<IReadOnlyList<AuthRoleAssignmentEntry>> GetAssignmentsAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    /// <summary>Grants a role to a user in the current tenant.</summary>
    /// <param name="userId">The target user's internal identifier.</param>
    /// <param name="tenantId">The target tenant identifier.</param>
    /// <param name="roleId">The role to grant.</param>
    /// <param name="expiresAtUtc">The optional expiration instant.</param>
    /// <param name="reason">The optional grant reason.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The new immutable assignment identifier.</returns>
    Task<Guid> AssignRoleAsync(
        Guid userId,
        Guid tenantId,
        Guid roleId,
        DateTimeOffset? expiresAtUtc = null,
        string? reason = null,
        CancellationToken cancellationToken = default);

    /// <summary>Logically revokes an assignment in the current tenant.</summary>
    /// <param name="assignmentId">The assignment to revoke.</param>
    /// <param name="reason">The optional revocation reason.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task RevokeRoleAsync(
        Guid assignmentId,
        string? reason = null,
        CancellationToken cancellationToken = default);
}
