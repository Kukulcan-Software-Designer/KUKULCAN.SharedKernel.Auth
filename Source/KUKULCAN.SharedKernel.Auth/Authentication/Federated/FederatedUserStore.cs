using KUKULCAN.SharedKernel.Auth.Authentication.Local;
using KUKULCAN.SharedKernel.Auth.Persistence;
using Microsoft.EntityFrameworkCore;

namespace KUKULCAN.SharedKernel.Auth.Authentication.Federated;

/// <summary>Persists and retrieves local users linked to federated identities.</summary>
public sealed class FederatedUserStore : IFederatedUserStore
{
    private readonly AuthDbContext _context;

    /// <summary>Initializes the federated user store.</summary>
    public FederatedUserStore(AuthDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
    }

    /// <inheritdoc />
    public async Task<LocalUser?> FindByFederatedIdentityAsync(
        string provider,
        string subject,
        CancellationToken cancellationToken = default)
    {
        var identity = await (from link in _context.FederatedIdentityLinks.AsNoTracking()
            join owner in _context.FederatedIdentities.IgnoreQueryFilters().AsNoTracking()
                on new { link.Provider, link.Subject } equals new { owner.Provider, owner.Subject }
            where link.Provider == provider && link.Subject == subject && link.UnlinkedAtUtc == null
            select owner)
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (identity is null)
            return null;

        var user = await _context.Users
            .IgnoreQueryFilters()
            .Include(entity => entity.Actor)
            .AsNoTracking()
            .SingleAsync(entity => entity.UserId == identity.UserId, cancellationToken)
            .ConfigureAwait(false);

        var hasActiveTenantAccess = await _context.TenantMemberships
            .AsNoTracking()
            .AnyAsync(entity => entity.UserId == user.UserId, cancellationToken)
            .ConfigureAwait(false);

        var tenantMemberships = await _context.TenantMemberships
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(entity => entity.UserId == user.UserId)
            .Select(entity => entity.TenantId)
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);

        return new LocalUser(
            user.UserId,
            user.Email,
            user.PasswordHash,
            tenantMemberships.Select(tenantId => new TenantMembership(tenantId)).ToArray(),
            hasActiveTenantAccess,
            user.IsActive,
            user.DeletedAtUtc,
            user.Actor?.IsActive ?? false);
    }
}
