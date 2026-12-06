namespace KUKULCAN.SharedKernel.Auth.Entities;

/// <summary>Identifies a human, service, or internal system actor for audit purposes.</summary>
public sealed class AuthActorEntity
{
    /// <summary>Gets or sets the actor identifier.</summary>
    public Guid ActorId { get; set; }
    /// <summary>Gets or sets the actor kind.</summary>
    public AuthActorType ActorType { get; set; }
    /// <summary>Gets or sets the associated user identifier for human actors.</summary>
    public Guid? UserId { get; set; }
    /// <summary>Gets or sets the stable actor code.</summary>
    public string Code { get; set; } = string.Empty;
    /// <summary>Gets or sets the optional display name.</summary>
    public string? Name { get; set; }
    /// <summary>Gets or sets whether the actor may perform new operations.</summary>
    public bool IsActive { get; set; } = true;
    /// <summary>Gets or sets the associated user for human actors.</summary>
    public AuthUserEntity? User { get; set; }
    /// <summary>Gets or sets assignments created by this actor.</summary>
    public ICollection<AuthRoleAssignmentEntity> AssignedRoleAssignments { get; set; } = [];
    /// <summary>Gets or sets assignments revoked by this actor.</summary>
    public ICollection<AuthRoleAssignmentEntity> RevokedRoleAssignments { get; set; } = [];
}

/// <summary>Defines the supported kinds of audit actors.</summary>
public enum AuthActorType
{
    /// <summary>A human user authenticated by the host.</summary>
    Human = 1,
    /// <summary>An authenticated application or automation service.</summary>
    Service = 2,
    /// <summary>An internal Auth operation.</summary>
    System = 3
}
