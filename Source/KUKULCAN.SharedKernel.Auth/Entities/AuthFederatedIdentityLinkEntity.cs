namespace KUKULCAN.SharedKernel.Auth.Entities;

/// <summary>Represents one immutable-in-time period during which an external identity is linked to its permanent owner.</summary>
public sealed class AuthFederatedIdentityLinkEntity
{
    /// <summary>Gets or sets the unique identifier for this individual link period.</summary>
    public Guid LinkId { get; set; }

    /// <summary>Gets or sets the external identity provider.</summary>
    public string Provider { get; set; } = string.Empty;

    /// <summary>Gets or sets the stable subject issued by the provider.</summary>
    public string Subject { get; set; } = string.Empty;

    /// <summary>Gets or sets the UTC instant when this link period began.</summary>
    public DateTimeOffset LinkedAtUtc { get; set; }

    /// <summary>Gets or sets the UTC instant when this link period ended; null means currently linked.</summary>
    public DateTimeOffset? UnlinkedAtUtc { get; set; }

    /// <summary>Gets or sets the permanent external identity ownership record.</summary>
    public AuthFederatedIdentityEntity Identity { get; set; } = null!;

    /// <summary>Gets or sets the provider-specific marker used to enforce one active link on MySQL.</summary>
    public int? ActiveMarker { get; set; }
}
