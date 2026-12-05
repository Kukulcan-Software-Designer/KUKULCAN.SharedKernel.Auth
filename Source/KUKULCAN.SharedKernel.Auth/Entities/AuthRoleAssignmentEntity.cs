namespace KUKULCAN.SharedKernel.Auth.Entities;

/// <summary>Represents an immutable historical grant of a role to a user in a tenant.</summary>
public sealed class AuthRoleAssignmentEntity
{
    /// <summary>Gets or sets the assignment identifier.</summary>
    public Guid AssignmentId { get; set; }
    /// <summary>Gets or sets the assigned user identifier.</summary>
    public Guid UserId { get; set; }
    /// <summary>Gets or sets the tenant identifier.</summary>
    public Guid TenantId { get; set; }
    /// <summary>Gets or sets the granted role identifier.</summary>
    public Guid RoleId { get; set; }
    /// <summary>Gets or sets the actor who granted the role.</summary>
    public Guid AssignedByActorId { get; set; }
    /// <summary>Gets or sets the UTC instant when the role was granted.</summary>
    public DateTimeOffset AssignedAtUtc { get; set; }
    /// <summary>Gets or sets the optional grant reason.</summary>
    public string? AssignmentReason { get; set; }
    /// <summary>Gets or sets the optional UTC expiration instant.</summary>
    public DateTimeOffset? ExpiresAtUtc { get; set; }
    /// <summary>Gets or sets the actor who revoked the role.</summary>
    public Guid? RevokedByActorId { get; set; }
    /// <summary>Gets or sets the UTC instant when the role was revoked.</summary>
    public DateTimeOffset? RevokedAtUtc { get; set; }
    /// <summary>Gets or sets the optional revocation reason.</summary>
    public string? RevocationReason { get; set; }
    /// <summary>Gets the MySQL generated marker used to emulate a filtered unique index.</summary>
    public int? NonRevokedMarker { get; private set; }
    /// <summary>Gets or sets the user's tenant membership.</summary>
    public AuthTenantMembershipEntity TenantMembership { get; set; } = null!;
    /// <summary>Gets or sets the granted role.</summary>
    public AuthBusinessRoleEntity Role { get; set; } = null!;
    /// <summary>Gets or sets the assigning actor.</summary>
    public AuthActorEntity AssignedByActor { get; set; } = null!;
    /// <summary>Gets or sets the revoking actor.</summary>
    public AuthActorEntity? RevokedByActor { get; set; }
}
