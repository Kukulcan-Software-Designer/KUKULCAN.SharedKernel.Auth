namespace KUKULCAN.SharedKernel.Auth.Entities;

/// <summary>Represents a shared business role belonging to a functional module.</summary>
public sealed class AuthBusinessRoleEntity
{
    /// <summary>Gets or sets the role identifier.</summary>
    public Guid RoleId { get; set; }
    /// <summary>Gets or sets the owning module identifier.</summary>
    public Guid ModuleId { get; set; }
    /// <summary>Gets or sets the canonical role code.</summary>
    public string Code { get; set; } = string.Empty;
    /// <summary>Gets or sets the display name.</summary>
    public string Name { get; set; } = string.Empty;
    /// <summary>Gets or sets the optional description.</summary>
    public string? Description { get; set; }
    /// <summary>Gets or sets whether the role is active.</summary>
    public bool IsActive { get; set; } = true;
    /// <summary>Gets or sets the owning module.</summary>
    public AuthModuleEntity Module { get; set; } = null!;
    /// <summary>Gets or sets the role-permission links.</summary>
    public ICollection<AuthBusinessRolePermissionEntity> Permissions { get; set; } = [];
    /// <summary>Gets or sets the role assignments.</summary>
    public ICollection<AuthRoleAssignmentEntity> Assignments { get; set; } = [];
}
