namespace KUKULCAN.SharedKernel.Auth.Entities;

/// <summary>Represents a persisted external identity linked to a local authentication user.</summary>
public sealed class AuthFederatedIdentityEntity
{
    /// <summary>Gets or sets the federated identity provider.</summary>
    public string Provider { get; set; } = string.Empty;

    /// <summary>Gets or sets the stable subject identifier issued by the provider.</summary>
    public string Subject { get; set; } = string.Empty;

    /// <summary>Gets or sets the associated local user identifier.</summary>
    public Guid UserId { get; set; }

    /// <summary>Gets or sets the associated local user.</summary>
    public AuthUserEntity User { get; set; } = null!;

    /// <summary>Gets or sets the permanent history of link periods for this external identity.</summary>
    public ICollection<AuthFederatedIdentityLinkEntity> Links { get; set; } = [];
}
