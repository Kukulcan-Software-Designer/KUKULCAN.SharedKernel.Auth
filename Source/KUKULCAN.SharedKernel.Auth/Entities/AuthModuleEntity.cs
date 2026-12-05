namespace KUKULCAN.SharedKernel.Auth.Entities;

/// <summary>Represents a shared functional module in the authorization catalog.</summary>
public sealed class AuthModuleEntity
{
    /// <summary>Gets or sets the module identifier.</summary>
    public Guid ModuleId { get; set; }
    /// <summary>Gets or sets the canonical module code.</summary>
    public string Code { get; set; } = string.Empty;
    /// <summary>Gets or sets the display name.</summary>
    public string Name { get; set; } = string.Empty;
    /// <summary>Gets or sets the optional description.</summary>
    public string? Description { get; set; }
    /// <summary>Gets or sets whether the module is active.</summary>
    public bool IsActive { get; set; } = true;
    /// <summary>Gets or sets the module permissions.</summary>
    public ICollection<AuthPermissionEntity> Permissions { get; set; } = [];
    /// <summary>Gets or sets the module roles.</summary>
    public ICollection<AuthBusinessRoleEntity> Roles { get; set; } = [];
}
