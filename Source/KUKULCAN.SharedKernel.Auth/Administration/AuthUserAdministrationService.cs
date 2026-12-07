using KUKULCAN.SharedKernel.Abstractions;
using KUKULCAN.SharedKernel.Auth.Authorization;
using KUKULCAN.SharedKernel.Auth.Entities;
using KUKULCAN.SharedKernel.Auth.Persistence;
using KUKULCAN.SharedKernel.Database.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace KUKULCAN.SharedKernel.Auth.Administration;

/// <summary>Executes authorized HUMAN account lifecycle transitions with atomic audit persistence.</summary>
public sealed class AuthUserAdministrationService : IAuthUserAdministrationService
{
    private const string AuthModuleCode = "AUTH";
    private const string ManagePermissionCode = "AUTH.USERS.MANAGE";
    private const string RestorePermissionCode = "AUTH.USERS.RESTORE";
    private const int MaximumReasonLength = 1000;

    private readonly AuthDbContext _dbContext;
    private readonly ITenantContext _tenantContext;
    private readonly IAuthActorContext _actorContext;
    private readonly IAuthAuthorizationService _authorizationService;
    private readonly IClock _clock;

    /// <summary>Initializes the account administration service.</summary>
    public AuthUserAdministrationService(AuthDbContext dbContext, ITenantContext tenantContext,
        IAuthActorContext actorContext, IAuthAuthorizationService authorizationService, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(tenantContext);
        ArgumentNullException.ThrowIfNull(actorContext);
        ArgumentNullException.ThrowIfNull(authorizationService);
        ArgumentNullException.ThrowIfNull(clock);
        _dbContext = dbContext;
        _tenantContext = tenantContext;
        _actorContext = actorContext;
        _authorizationService = authorizationService;
        _clock = clock;
    }

    /// <inheritdoc />
    public Task DeactivateAsync(Guid userId, string? reason = null, CancellationToken cancellationToken = default)
        => ExecuteAsync(userId, "ACCOUNT.DEACTIVATED", ManagePermissionCode, user =>
        {
            if (user.DeletedAtUtc is not null)
                throw new AuthUserLifecycleConflictException("A deleted account cannot be deactivated again.");
            user.IsActive = false;
        }, reason, cancellationToken);

    /// <inheritdoc />
    public Task ReactivateAsync(Guid userId, string? reason = null, CancellationToken cancellationToken = default)
        => ExecuteAsync(userId, "ACCOUNT.REACTIVATED", ManagePermissionCode, user =>
        {
            if (user.DeletedAtUtc is not null)
                throw new AuthUserLifecycleConflictException("A deleted account must be restored before it can be reactivated.");
            user.IsActive = true;
        }, reason, cancellationToken);

    /// <inheritdoc />
    public Task DeleteAsync(Guid userId, string? reason = null, CancellationToken cancellationToken = default)
        => ExecuteAsync(userId, "ACCOUNT.DELETED", ManagePermissionCode, user =>
        {
            if (user.DeletedAtUtc is not null)
                throw new AuthUserLifecycleConflictException("The account is already deleted.");
            user.IsActive = false;
            user.DeletedAtUtc = _clock.UtcNow;
        }, reason, cancellationToken);

    /// <inheritdoc />
    public Task RestoreAsync(Guid userId, string? reason = null, CancellationToken cancellationToken = default)
        => ExecuteAsync(userId, "ACCOUNT.RESTORED", RestorePermissionCode, user =>
        {
            if (user.DeletedAtUtc is null)
                throw new AuthUserLifecycleConflictException("The account is not deleted.");
            user.DeletedAtUtc = null;
            user.IsActive = false;
        }, reason, cancellationToken);

    private async Task ExecuteAsync(Guid userId, string operation, string requiredPermission,
        Action<AuthUserEntity> transition, string? reason, CancellationToken cancellationToken)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("The user identifier cannot be empty.", nameof(userId));
        if (reason?.Length > MaximumReasonLength)
            throw new ArgumentException($"The reason cannot exceed {MaximumReasonLength} characters.", nameof(reason));

        var actorId = _actorContext.ActorId;
        try
        {
            if (actorId == Guid.Empty)
                throw new AuthActorUnavailableException();

            var actor = await _dbContext.Actors.AsNoTracking()
            .SingleOrDefaultAsync(value => value.ActorId == actorId, cancellationToken).ConfigureAwait(false);
            if (actor is null || !actor.IsActive || actor.ActorType != AuthActorType.Human
                || actor.UserId is null || actor.ActorId != actor.UserId.Value || _tenantContext.TenantId == Guid.Empty)
                throw new AuthActorUnavailableException();

            if (!await _authorizationService.IsAuthorizedAsync(actor.UserId.Value, _tenantContext.TenantId,
                    AuthModuleCode, requiredPermission, cancellationToken).ConfigureAwait(false))
                throw new AuthAuthorizationDeniedException($"The actor does not have '{requiredPermission}' in the current tenant.");

            var user = await _dbContext.Users.SingleOrDefaultAsync(value => value.UserId == userId, cancellationToken)
                .ConfigureAwait(false) ?? throw new AuthUserLifecycleUnavailableException();

            transition(user);
            _dbContext.IdentityAuditEvents.Add(new AuthIdentityAuditEventEntity
            {
                EventId = Guid.NewGuid(),
                UserId = userId,
                ActorId = actorId,
                Operation = operation,
                OccurredAtUtc = _clock.UtcNow,
                Result = "Succeeded",
                Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim()
            });

            // One relational SaveChanges transaction commits or rolls back both rows.
            await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is AuthActorUnavailableException
            or AuthAuthorizationDeniedException
            or AuthUserLifecycleConflictException
            or AuthUserLifecycleUnavailableException)
        {
            _dbContext.IdentityAuditEvents.Add(new AuthIdentityAuditEventEntity
            {
                EventId = Guid.NewGuid(),
                UserId = userId,
                ActorId = actorId == Guid.Empty ? null : actorId,
                Operation = operation,
                OccurredAtUtc = _clock.UtcNow,
                Result = "Rejected",
                Reason = exception.GetType().Name
            });
            await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            throw;
        }
    }
}
