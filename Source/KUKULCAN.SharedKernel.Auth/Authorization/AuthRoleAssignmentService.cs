using KUKULCAN.SharedKernel.Abstractions;
using KUKULCAN.SharedKernel.Auth.Entities;
using KUKULCAN.SharedKernel.Auth.Persistence;
using KUKULCAN.SharedKernel.Database.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace KUKULCAN.SharedKernel.Auth.Authorization;

/// <summary>Creates and revokes role assignments with tenant isolation and immutable audit history.</summary>
public sealed class AuthRoleAssignmentService : IAuthRoleAssignmentService
{
    private const string AuthModuleCode = "AUTH";
    private const string AssignPermissionCode = "AUTH.ROLE_ASSIGNMENT.ASSIGN";
    private const string RevokePermissionCode = "AUTH.ROLE_ASSIGNMENT.REVOKE";
    private const string ReadPermissionCode = "AUTH.ROLE_ASSIGNMENT.READ";
    private const int MaximumReasonLength = 1000;

    private readonly AuthDbContext _dbContext;
    private readonly ITenantContext _tenantContext;
    private readonly IClock _clock;
    private readonly IAuthActorContext _actorContext;
    private readonly IAuthAuthorizationService _authorizationService;

    /// <summary>Initializes the tenant-scoped role assignment service.</summary>
    public AuthRoleAssignmentService(
        AuthDbContext dbContext,
        ITenantContext tenantContext,
        IClock clock,
        IAuthActorContext actorContext,
        IAuthAuthorizationService authorizationService)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(tenantContext);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(actorContext);
        ArgumentNullException.ThrowIfNull(authorizationService);

        _dbContext = dbContext;
        _tenantContext = tenantContext;
        _clock = clock;
        _actorContext = actorContext;
        _authorizationService = authorizationService;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AuthRoleAssignmentEntry>> GetAssignmentsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        ValidateIdentifier(userId, nameof(userId));

        var tenantId = _tenantContext.TenantId;
        if (tenantId == Guid.Empty)
        {
            throw new AuthTenantContextMismatchException();
        }

        var actor = await ResolveActorAsync(tenantId, cancellationToken).ConfigureAwait(false);
        if (actor.ActorType == AuthActorType.Human)
        {
            var canRead = await _authorizationService.IsAuthorizedAsync(
                actor.UserId!.Value,
                tenantId,
                AuthModuleCode,
                ReadPermissionCode,
                cancellationToken).ConfigureAwait(false);

            if (!canRead)
            {
                throw new AuthAuthorizationDeniedException(
                    "The actor does not have AUTH.ROLE_ASSIGNMENT.READ in the current tenant.");
            }
        }

        var targetMembershipExists = await _dbContext.TenantMemberships
            .AsNoTracking()
            .AnyAsync(
                membership => membership.UserId == userId && membership.TenantId == tenantId,
                cancellationToken)
            .ConfigureAwait(false);

        if (!targetMembershipExists)
        {
            throw new AuthTenantMembershipException();
        }

        return await _dbContext.RoleAssignments
            .AsNoTracking()
            .Where(assignment => assignment.UserId == userId && assignment.TenantId == tenantId)
            .OrderByDescending(assignment => assignment.AssignedAtUtc)
            .ThenBy(assignment => assignment.AssignmentId)
            .Select(assignment => new AuthRoleAssignmentEntry(
                assignment.AssignmentId,
                assignment.UserId,
                assignment.TenantId,
                assignment.RoleId,
                assignment.Role.Code,
                assignment.Role.Name,
                assignment.Role.ModuleId,
                assignment.Role.Module.Code,
                assignment.AssignedByActorId,
                assignment.AssignedAtUtc,
                assignment.AssignmentReason,
                assignment.ExpiresAtUtc,
                assignment.RevokedByActorId,
                assignment.RevokedAtUtc,
                assignment.RevocationReason))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<Guid> AssignRoleAsync(
        Guid userId,
        Guid tenantId,
        Guid roleId,
        DateTimeOffset? expiresAtUtc = null,
        string? reason = null,
        CancellationToken cancellationToken = default)
    {
        ValidateIdentifier(userId, nameof(userId));
        ValidateIdentifier(tenantId, nameof(tenantId));
        ValidateIdentifier(roleId, nameof(roleId));
        ValidateReason(reason);
        EnsureCurrentTenant(tenantId);

        var targetMembershipExists = await _dbContext.TenantMemberships
            .AsNoTracking()
            .AnyAsync(
                membership => membership.UserId == userId && membership.TenantId == tenantId,
                cancellationToken)
            .ConfigureAwait(false);

        if (!targetMembershipExists)
        {
            throw new AuthTenantMembershipException();
        }

        var role = await _dbContext.BusinessRoles
            .AsNoTracking()
            .Include(value => value.Module)
            .Include(value => value.Permissions)
                .ThenInclude(value => value.Permission)
            .SingleOrDefaultAsync(value => value.RoleId == roleId, cancellationToken)
            .ConfigureAwait(false);

        if (role is null || !role.IsActive || !role.Module.IsActive)
        {
            throw new AuthRoleUnavailableException();
        }

        var actor = await ResolveActorAsync(tenantId, cancellationToken).ConfigureAwait(false);
        await AuthorizeActorForGrantAsync(actor, tenantId, role, cancellationToken)
            .ConfigureAwait(false);

        var assignmentId = Guid.NewGuid();
        var nowUtc = _clock.UtcNow.ToUniversalTime();

        _dbContext.RoleAssignments.Add(new AuthRoleAssignmentEntity
        {
            AssignmentId = assignmentId,
            UserId = userId,
            TenantId = tenantId,
            RoleId = roleId,
            AssignedByActorId = actor.ActorId,
            AssignedAtUtc = nowUtc,
            ExpiresAtUtc = expiresAtUtc?.ToUniversalTime(),
            AssignmentReason = reason
        });

        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return assignmentId;
    }

    /// <inheritdoc />
    public async Task RevokeRoleAsync(
        Guid assignmentId,
        string? reason = null,
        CancellationToken cancellationToken = default)
    {
        ValidateIdentifier(assignmentId, nameof(assignmentId));
        ValidateReason(reason);

        var tenantId = _tenantContext.TenantId;
        if (tenantId == Guid.Empty)
        {
            throw new AuthTenantContextMismatchException();
        }

        var assignment = await _dbContext.RoleAssignments
            .SingleOrDefaultAsync(
                value => value.AssignmentId == assignmentId && value.TenantId == tenantId,
                cancellationToken)
            .ConfigureAwait(false);

        if (assignment is null)
        {
            throw new AuthRoleAssignmentUnavailableException();
        }

        if (assignment.RevokedAtUtc is not null || assignment.RevokedByActorId is not null)
        {
            throw new AuthRoleAssignmentAlreadyRevokedException();
        }

        var actor = await ResolveActorAsync(tenantId, cancellationToken).ConfigureAwait(false);
        await AuthorizeActorForRevocationAsync(actor, tenantId, cancellationToken)
            .ConfigureAwait(false);

        assignment.RevokedAtUtc = _clock.UtcNow.ToUniversalTime();
        assignment.RevokedByActorId = actor.ActorId;
        assignment.RevocationReason = reason;

        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<AuthActorEntity> ResolveActorAsync(
        Guid tenantId,
        CancellationToken cancellationToken)
    {
        var actorId = _actorContext.ActorId;
        ValidateIdentifier(actorId, nameof(IAuthActorContext.ActorId));

        var actor = await _dbContext.Actors
            .AsNoTracking()
            .SingleOrDefaultAsync(value => value.ActorId == actorId, cancellationToken)
            .ConfigureAwait(false);

        if (actor is null || !actor.IsActive || actor.ActorType == AuthActorType.System)
        {
            throw new AuthActorUnavailableException();
        }

        if (actor.ActorType == AuthActorType.Human)
        {
            if (actor.UserId is null || actor.ActorId != actor.UserId.Value)
            {
                throw new AuthActorUnavailableException();
            }

            var actorBelongsToTenant = await _dbContext.TenantMemberships
                .AsNoTracking()
                .AnyAsync(
                    membership => membership.UserId == actor.UserId && membership.TenantId == tenantId,
                    cancellationToken)
                .ConfigureAwait(false);

            if (!actorBelongsToTenant)
            {
                throw new AuthAuthorizationDeniedException(
                    "The human actor does not belong to the requested tenant.");
            }
        }

        return actor;
    }

    private async Task AuthorizeActorForGrantAsync(
        AuthActorEntity actor,
        Guid tenantId,
        AuthBusinessRoleEntity role,
        CancellationToken cancellationToken)
    {
        if (actor.ActorType == AuthActorType.Service)
        {
            // The host must authenticate the service and populate IAuthActorContext from that trusted identity.
            return;
        }

        var userId = actor.UserId!.Value;
        var canAssign = await _authorizationService.IsAuthorizedAsync(
            userId,
            tenantId,
            AuthModuleCode,
            AssignPermissionCode,
            cancellationToken).ConfigureAwait(false);

        if (!canAssign)
        {
            throw new AuthAuthorizationDeniedException(
                "The actor does not have AUTH.ROLE_ASSIGNMENT.ASSIGN in the requested tenant.");
        }

        foreach (var rolePermission in role.Permissions)
        {
            var canDelegatePermission = await _authorizationService.IsAuthorizedAsync(
                userId,
                tenantId,
                role.Module.Code,
                rolePermission.Permission.Code,
                cancellationToken).ConfigureAwait(false);

            if (!canDelegatePermission)
            {
                throw new AuthAuthorizationDeniedException(
                    $"The actor cannot delegate permission '{rolePermission.Permission.Code}'.");
            }
        }
    }

    private async Task AuthorizeActorForRevocationAsync(
        AuthActorEntity actor,
        Guid tenantId,
        CancellationToken cancellationToken)
    {
        if (actor.ActorType == AuthActorType.Service)
        {
            // The host must authenticate the service and populate IAuthActorContext from that trusted identity.
            return;
        }

        var canRevoke = await _authorizationService.IsAuthorizedAsync(
            actor.UserId!.Value,
            tenantId,
            AuthModuleCode,
            RevokePermissionCode,
            cancellationToken).ConfigureAwait(false);

        if (!canRevoke)
        {
            throw new AuthAuthorizationDeniedException(
                "The actor does not have AUTH.ROLE_ASSIGNMENT.REVOKE in the requested tenant.");
        }
    }

    private void EnsureCurrentTenant(Guid tenantId)
    {
        if (_tenantContext.TenantId != tenantId)
        {
            throw new AuthTenantContextMismatchException();
        }
    }

    private static void ValidateIdentifier(Guid value, string parameterName)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("The identifier cannot be empty.", parameterName);
        }
    }

    private static void ValidateReason(string? reason)
    {
        if (reason?.Length > MaximumReasonLength)
        {
            throw new ArgumentException(
                $"A reason cannot exceed {MaximumReasonLength} characters.",
                nameof(reason));
        }
    }
}
