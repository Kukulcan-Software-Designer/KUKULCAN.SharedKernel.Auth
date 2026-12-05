namespace KUKULCAN.SharedKernel.Auth.Entities;

/// <summary>Links a business role to a permission within the same module.</summary>
public sealed class AuthBusinessRolePermissionEntity
{
    /// <summary>Gets or sets the role identifier.</summary>
    public Guid RoleId { get; set; }
    /// <summary>Gets or sets the permission identifier.</summary>
    public Guid PermissionId { get; set; }
    /// <summary>Gets or sets the shared module identifier.</summary>
    public Guid ModuleId { get; set; }
    /// <summary>Gets or sets the linked role.</summary>
    public AuthBusinessRoleEntity Role { get; set; } = null!;
    /// <summary>Gets or sets the linked permission.</summary>
    public AuthPermissionEntity Permission { get; set; } = null!;
}
