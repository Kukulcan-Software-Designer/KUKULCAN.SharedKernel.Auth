namespace KUKULCAN.SharedKernel.Auth.Entities;

/// <summary>Stores an immutable audit event for an identity operation or security decision.</summary>
public sealed class AuthIdentityAuditEventEntity
{
    /// <summary>Gets or sets the event identifier.</summary>
    public Guid EventId { get; set; }
    /// <summary>Gets or sets the affected internal user identifier, when known.</summary>
    public Guid? UserId { get; set; }
    /// <summary>Gets or sets the trusted actor identifier, when known.</summary>
    public Guid? ActorId { get; set; }
    /// <summary>Gets or sets the canonical identity operation code.</summary>
    public string Operation { get; set; } = string.Empty;
    /// <summary>Gets or sets the UTC instant when the event occurred.</summary>
    public DateTimeOffset OccurredAtUtc { get; set; }
    /// <summary>Gets or sets the operation result.</summary>
    public string Result { get; set; } = string.Empty;
    /// <summary>Gets or sets the optional non-sensitive reason.</summary>
    public string? Reason { get; set; }
    /// <summary>Gets or sets the external identity provider, when applicable.</summary>
    public string? Provider { get; set; }
    /// <summary>Gets or sets the optional correlation identifier.</summary>
    public Guid? CorrelationId { get; set; }
}
