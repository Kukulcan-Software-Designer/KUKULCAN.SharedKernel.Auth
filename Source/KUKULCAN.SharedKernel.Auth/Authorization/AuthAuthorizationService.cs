using KUKULCAN.SharedKernel.Abstractions;
using KUKULCAN.SharedKernel.Auth.Persistence;
using KUKULCAN.SharedKernel.Auth.Entities;
using KUKULCAN.SharedKernel.Database.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace KUKULCAN.SharedKernel.Auth.Authorization;

/// <summary>Resolves authorization from current persisted RBAC state.</summary>
public sealed class AuthAuthorizationService : IAuthAuthorizationService
{
    private readonly AuthDbContext _dbContext;
    private readonly ITenantContext _tenantContext;
    private readonly IClock _clock;

    /// <summary>Initializes the authorization service.</summary>
    public AuthAuthorizationService(
        AuthDbContext dbContext,
        ITenantContext tenantContext,
        IClock clock)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(tenantContext);
        ArgumentNullException.ThrowIfNull(clock);

        _dbContext = dbContext;
        _tenantContext = tenantContext;
        _clock = clock;
    }

    /// <inheritdoc />
    public async Task<bool> IsHumanContextValidAsync(
        Guid userId,
        Guid tenantId,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("The user identifier cannot be empty.", nameof(userId));
        }

        if (tenantId == Guid.Empty)
        {
            throw new ArgumentException("The tenant identifier cannot be empty.", nameof(tenantId));
        }

        if (_tenantContext.TenantId != tenantId)
        {
            return false;
        }

        var humanAccountIsAvailable = await _dbContext.Users
            .AsNoTracking()
            .AnyAsync(
                user => user.UserId == userId
                    && user.IsActive
                    && user.DeletedAtUtc == null
                    && user.Actor != null
                    && user.Actor.ActorId == userId
                    && user.Actor.UserId == userId
                    && user.Actor.ActorType == AuthActorType.Human
                    && user.Actor.IsActive,
                cancellationToken)
            .ConfigureAwait(false);

        if (!humanAccountIsAvailable)
        {
            return false;
        }

        return await _dbContext.TenantMemberships
            .AsNoTracking()
            .AnyAsync(
                membership => membership.UserId == userId && membership.TenantId == tenantId,
                cancellationToken)
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<bool> IsAuthorizedAsync(
        Guid userId,
        Guid tenantId,
        string moduleCode,
        string permissionCode,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("The user identifier cannot be empty.", nameof(userId));
        }

        if (tenantId == Guid.Empty)
        {
            throw new ArgumentException("The tenant identifier cannot be empty.", nameof(tenantId));
        }

        var normalizedModuleCode = AuthCodeNormalizer.Normalize(moduleCode);
        var normalizedPermissionCode = AuthCodeNormalizer.Normalize(permissionCode);

        if (_tenantContext.TenantId != tenantId)
        {
            return false;
        }

        var humanAccountIsAvailable = await _dbContext.Users
            .AsNoTracking()
            .AnyAsync(
                user => user.UserId == userId
                    && user.IsActive
                    && user.DeletedAtUtc == null
                    && user.Actor != null
                    && user.Actor.IsActive,
                cancellationToken)
            .ConfigureAwait(false);

        if (!humanAccountIsAvailable)
        {
            return false;
        }

        var nowUtc = _clock.UtcNow;

        var belongsToTenant = await _dbContext.TenantMemberships
            .AsNoTracking()
            .AnyAsync(
                membership => membership.UserId == userId && membership.TenantId == tenantId,
                cancellationToken)
            .ConfigureAwait(false);

        if (!belongsToTenant)
        {
            return false;
        }

        return await _dbContext.RoleAssignments
            .AsNoTracking()
            .Where(assignment =>
                assignment.UserId == userId
                && assignment.TenantId == tenantId
                && assignment.RevokedAtUtc == null
                && (assignment.ExpiresAtUtc == null || assignment.ExpiresAtUtc > nowUtc)
                && assignment.Role.IsActive
                && assignment.Role.Module.IsActive
                && assignment.Role.Module.Code == normalizedModuleCode)
            .SelectMany(assignment => assignment.Role.Permissions)
            .AnyAsync(
                rolePermission =>
                    rolePermission.Permission.IsActive
                    && rolePermission.Permission.Code == normalizedPermissionCode,
                cancellationToken)
            .ConfigureAwait(false);
    }
}
