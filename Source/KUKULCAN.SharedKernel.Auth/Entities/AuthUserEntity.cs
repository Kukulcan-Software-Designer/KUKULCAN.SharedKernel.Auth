namespace KUKULCAN.SharedKernel.Auth.Entities;

/// <summary>Represents the persisted local authentication identity.</summary>
public sealed class AuthUserEntity
{
    /// <summary>Gets or sets the stable user identifier.</summary>
    public Guid UserId { get; set; }

    /// <summary>Gets or sets the canonical email address used for local login.</summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>Gets or sets the optional local password hash.</summary>
    public string? PasswordHash { get; set; }

    /// <summary>Gets or sets whether the human account is enabled for authentication.</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>Gets or sets the UTC instant when the account was logically deleted.</summary>
    public DateTimeOffset? DeletedAtUtc { get; set; }

    /// <summary>Gets or sets the user's tenant memberships.</summary>
    public ICollection<AuthTenantMembershipEntity> TenantMemberships { get; set; } = [];

    /// <summary>Gets or sets the user's federated identities.</summary>
    public ICollection<AuthFederatedIdentityEntity> FederatedIdentities { get; set; } = [];

    /// <summary>Gets or sets the audit actor associated with this user.</summary>
    public AuthActorEntity? Actor { get; set; }
}
