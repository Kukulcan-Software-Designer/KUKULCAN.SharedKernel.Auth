namespace KUKULCAN.SharedKernel.Auth.Entities;

/// <summary>Represents an atomic permission belonging to a functional module.</summary>
public sealed class AuthPermissionEntity
{
    /// <summary>Gets or sets the permission identifier.</summary>
    public Guid PermissionId { get; set; }
    /// <summary>Gets or sets the owning module identifier.</summary>
    public Guid ModuleId { get; set; }
    /// <summary>Gets or sets the canonical permission code.</summary>
    public string Code { get; set; } = string.Empty;
    /// <summary>Gets or sets the display name.</summary>
    public string Name { get; set; } = string.Empty;
    /// <summary>Gets or sets the optional description.</summary>
    public string? Description { get; set; }
    /// <summary>Gets or sets whether the permission is active.</summary>
    public bool IsActive { get; set; } = true;
    /// <summary>Gets or sets the owning module.</summary>
    public AuthModuleEntity Module { get; set; } = null!;
    /// <summary>Gets or sets the roles containing this permission.</summary>
    public ICollection<AuthBusinessRolePermissionEntity> Roles { get; set; } = [];
}
