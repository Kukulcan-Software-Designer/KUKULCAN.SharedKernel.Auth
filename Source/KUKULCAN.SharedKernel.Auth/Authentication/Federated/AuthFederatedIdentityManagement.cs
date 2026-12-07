using KUKULCAN.SharedKernel.Abstractions;
using KUKULCAN.SharedKernel.Auth.Authorization;
using KUKULCAN.SharedKernel.Auth.Entities;
using KUKULCAN.SharedKernel.Auth.Persistence;
using KUKULCAN.SharedKernel.Database.Abstractions;
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace KUKULCAN.SharedKernel.Auth.Authentication.Federated;

/// <summary>Manages authenticated HUMAN users' federated identity links and their permanent history.</summary>
public interface IAuthFederatedIdentityManagementService
{
    /// <summary>Links a validated external identity to the currently authenticated HUMAN account and returns the new link identifier.</summary>
    Task<Guid> LinkAsync(FederatedAuthenticationRequest request, CancellationToken cancellationToken = default);

    /// <summary>Unlinks one active link belonging to the currently authenticated HUMAN account.</summary>
    Task UnlinkAsync(Guid linkId, CancellationToken cancellationToken = default);
}

/// <summary>Base exception for federated identity management failures.</summary>
public class AuthFederatedIdentityManagementException : InvalidOperationException
{
    /// <summary>Initializes a federated identity management exception.</summary>
    public AuthFederatedIdentityManagementException(string message) : base(message) { }
}

/// <summary>Indicates that an external identity is already owned by another internal user or is already linked.</summary>
public sealed class AuthFederatedIdentityConflictException : AuthFederatedIdentityManagementException
{
    /// <summary>Initializes an ownership or active-link conflict exception.</summary>
    public AuthFederatedIdentityConflictException() : base("The federated identity cannot be linked in its current state.") { }
}

/// <summary>Indicates that the requested active federated link is unavailable to the current user.</summary>
public sealed class AuthFederatedIdentityUnavailableException : AuthFederatedIdentityManagementException
{
    /// <summary>Initializes an unavailable federated identity exception.</summary>
    public AuthFederatedIdentityUnavailableException() : base("The federated identity link is unavailable.") { }
}

/// <summary>Indicates that unlinking would leave the account without an authentication method.</summary>
public sealed class AuthFederatedIdentityLastAuthenticationMethodException : AuthFederatedIdentityManagementException
{
    /// <summary>Initializes a last-authentication-method exception.</summary>
    public AuthFederatedIdentityLastAuthenticationMethodException()
        : base("At least one authentication method must remain linked to the account.") { }
}

/// <summary>Validates ownership and credentials before recording federated identity link history.</summary>
public sealed class AuthFederatedIdentityManagementService : IAuthFederatedIdentityManagementService
{
    private const int MaximumSubjectLength = 450;
    private const string LinkOperation = "FEDERATED.IDENTITY.LINKED";
    private const string UnlinkOperation = "FEDERATED.IDENTITY.UNLINKED";

    private readonly AuthDbContext _dbContext;
    private readonly IReadOnlyCollection<IFederatedAuthenticationProvider> _providers;
    private readonly IAuthActorContext _actorContext;
    private readonly IClock _clock;

    /// <summary>Initializes the federated identity management service.</summary>
    public AuthFederatedIdentityManagementService(AuthDbContext dbContext,
        IEnumerable<IFederatedAuthenticationProvider> providers, IAuthActorContext actorContext, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(providers);
        ArgumentNullException.ThrowIfNull(actorContext);
        ArgumentNullException.ThrowIfNull(clock);
        _dbContext = dbContext;
        _providers = providers.ToArray();
        _actorContext = actorContext;
        _clock = clock;
    }

    /// <inheritdoc />
    public Task<Guid> LinkAsync(FederatedAuthenticationRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.Provider))
            throw new ArgumentException("Provider is required.", nameof(request));
        return ExecuteAuditedAsync(LinkOperation, request.Provider, async actor =>
        {
            var provider = _providers.FirstOrDefault(value =>
                string.Equals(value.Provider, request.Provider, StringComparison.OrdinalIgnoreCase));
            if (provider is null)
                throw new AuthFederatedIdentityUnavailableException();

            var credential = await provider.AuthenticateAsync(request, cancellationToken).ConfigureAwait(false);
            if (credential.IsFailure || !string.Equals(credential.Value.Provider, provider.Provider,
                    StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(credential.Value.Subject)
                || credential.Value.Subject.Length > MaximumSubjectLength)
                throw new AuthFederatedIdentityUnavailableException();

            var linkId = Guid.NewGuid();
            return await ExecuteSerializableAsync(async () =>
            {
                var identity = await _dbContext.FederatedIdentities
                    .SingleOrDefaultAsync(value => value.Provider == provider.Provider
                        && value.Subject == credential.Value.Subject, cancellationToken).ConfigureAwait(false);

                if (identity is not null && identity.UserId != actor.UserId)
                    throw new AuthFederatedIdentityConflictException();

                if (identity is not null && await _dbContext.FederatedIdentityLinks.AnyAsync(value =>
                        value.Provider == provider.Provider && value.Subject == credential.Value.Subject
                        && value.UnlinkedAtUtc == null, cancellationToken).ConfigureAwait(false))
                    throw new AuthFederatedIdentityConflictException();

                identity ??= new AuthFederatedIdentityEntity
                {
                    Provider = provider.Provider,
                    Subject = credential.Value.Subject,
                    UserId = actor.UserId
                };
                if (_dbContext.Entry(identity).State == EntityState.Detached)
                    _dbContext.FederatedIdentities.Add(identity);

                _dbContext.FederatedIdentityLinks.Add(new AuthFederatedIdentityLinkEntity
                {
                    LinkId = linkId,
                    Provider = provider.Provider,
                    Subject = credential.Value.Subject,
                    LinkedAtUtc = _clock.UtcNow,
                    Identity = identity
                });
                _dbContext.IdentityAuditEvents.Add(CreateAudit(actor, LinkOperation, "Succeeded",
                    provider.Provider, linkId, null));
                await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                return linkId;
            }, cancellationToken).ConfigureAwait(false);
        }, cancellationToken);
    }

    /// <inheritdoc />
    public Task UnlinkAsync(Guid linkId, CancellationToken cancellationToken = default)
    {
        if (linkId == Guid.Empty)
            throw new ArgumentException("The link identifier cannot be empty.", nameof(linkId));
        return ExecuteAuditedAsync(UnlinkOperation, null, async actor =>
        {
            return await ExecuteSerializableAsync(async () =>
            {
                var link = await _dbContext.FederatedIdentityLinks
                    .Include(value => value.Identity)
                    .SingleOrDefaultAsync(value => value.LinkId == linkId && value.UnlinkedAtUtc == null,
                        cancellationToken).ConfigureAwait(false);

                if (link is null || link.Identity.UserId != actor.UserId)
                    throw new AuthFederatedIdentityUnavailableException();

                var user = await _dbContext.Users.SingleAsync(value => value.UserId == actor.UserId, cancellationToken)
                    .ConfigureAwait(false);
                var hasLocalPassword = !string.IsNullOrWhiteSpace(user.PasswordHash);
                var hasAnotherFederatedMethod = await (from activeLink in _dbContext.FederatedIdentityLinks
                    join identity in _dbContext.FederatedIdentities
                        on new { activeLink.Provider, activeLink.Subject } equals new { identity.Provider, identity.Subject }
                    where identity.UserId == actor.UserId && activeLink.UnlinkedAtUtc == null
                          && activeLink.LinkId != link.LinkId
                    select activeLink.LinkId).AnyAsync(cancellationToken).ConfigureAwait(false);

                if (!hasLocalPassword && !hasAnotherFederatedMethod)
                    throw new AuthFederatedIdentityLastAuthenticationMethodException();

                link.UnlinkedAtUtc = _clock.UtcNow;
                _dbContext.IdentityAuditEvents.Add(CreateAudit(actor, UnlinkOperation, "Succeeded",
                    link.Provider, link.LinkId, null));
                await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                return true;
            }, cancellationToken).ConfigureAwait(false);
        }, cancellationToken);
    }

    private async Task<T> ExecuteAuditedAsync<T>(string operation, string? provider,
        Func<ActorIdentity, Task<T>> action, CancellationToken cancellationToken)
    {
        ActorIdentity? actor = null;
        try
        {
            actor = await ResolveActorAsync(cancellationToken).ConfigureAwait(false);
            return await action(actor).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is AuthActorUnavailableException
            or AuthFederatedIdentityManagementException or DbUpdateException)
        {
            _dbContext.ChangeTracker.Clear();
            _dbContext.IdentityAuditEvents.Add(CreateAudit(actor, operation, "Rejected", provider,
                Guid.NewGuid(), exception.GetType().Name));
            await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            throw;
        }
    }

    private async Task ExecuteAuditedAsync(string operation, string? provider,
        Func<ActorIdentity, Task> action, CancellationToken cancellationToken)
        => await ExecuteAuditedAsync<object?>(operation, provider, async actor =>
        {
            await action(actor).ConfigureAwait(false);
            return null;
        }, cancellationToken).ConfigureAwait(false);

    private async Task<T> ExecuteSerializableAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken)
    {
        var strategy = _dbContext.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            _dbContext.ChangeTracker.Clear();
            await using var transaction = await _dbContext.Database
                .BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken).ConfigureAwait(false);
            var result = await action().ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return result;
        }).ConfigureAwait(false);
    }

    private async Task<ActorIdentity> ResolveActorAsync(CancellationToken cancellationToken)
    {
        var actorId = _actorContext.ActorId;
        if (actorId == Guid.Empty)
            throw new AuthActorUnavailableException();

        var actor = await _dbContext.Actors.AsNoTracking()
            .SingleOrDefaultAsync(value => value.ActorId == actorId, cancellationToken).ConfigureAwait(false);
        if (actor is null || !actor.IsActive || actor.ActorType != AuthActorType.Human
            || actor.UserId is null || actor.UserId.Value != actorId)
            throw new AuthActorUnavailableException();

        var user = await _dbContext.Users.AsNoTracking()
            .SingleOrDefaultAsync(value => value.UserId == actor.UserId.Value, cancellationToken).ConfigureAwait(false);
        if (user is null || !user.IsActive || user.DeletedAtUtc is not null)
            throw new AuthActorUnavailableException();

        return new ActorIdentity(user.UserId, actorId);
    }

    private AuthIdentityAuditEventEntity CreateAudit(ActorIdentity? actor, string operation, string result,
        string? provider, Guid correlationId, string? reason)
        => new()
        {
            EventId = Guid.NewGuid(),
            UserId = actor?.UserId,
            ActorId = actor?.ActorId,
            Operation = operation,
            OccurredAtUtc = _clock.UtcNow,
            Result = result,
            Provider = provider,
            CorrelationId = correlationId,
            Reason = reason
        };

    private sealed record ActorIdentity(Guid UserId, Guid ActorId);
}
