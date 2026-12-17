namespace KUKULCAN.SharedKernel.Auth.Authorization;

/// <summary>Administrates the shared module, permission, and business-role catalogs.</summary>
/// <remarks>Catalog records are deactivated, never physically deleted. Codes may be changed through the authorized update operations and are normalized centrally.</remarks>
public interface IAuthCatalogAdministrationService
{
    /// <summary>Lists all modules, including inactive catalog entries.</summary>
    Task<IReadOnlyList<AuthModuleCatalogEntry>> GetModulesAsync(CancellationToken cancellationToken = default);
    /// <summary>Gets one module by its stable identifier.</summary>
    Task<AuthModuleCatalogEntry> GetModuleAsync(Guid moduleId, CancellationToken cancellationToken = default);
    /// <summary>Lists all permissions belonging to a module, including inactive entries.</summary>
    Task<IReadOnlyList<AuthPermissionCatalogEntry>> GetPermissionsAsync(Guid moduleId, CancellationToken cancellationToken = default);
    /// <summary>Lists all roles belonging to a module, including inactive entries.</summary>
    Task<IReadOnlyList<AuthBusinessRoleCatalogEntry>> GetRolesAsync(Guid moduleId, CancellationToken cancellationToken = default);
    /// <summary>Lists all permissions linked to a role, including inactive permissions.</summary>
    Task<IReadOnlyList<AuthPermissionCatalogEntry>> GetRolePermissionsAsync(Guid roleId, CancellationToken cancellationToken = default);

    /// <summary>Creates a shared functional module.</summary>
    Task<Guid> CreateModuleAsync(string code, string name, string? description = null, CancellationToken cancellationToken = default);
    /// <summary>Updates a module's code and display metadata while preserving its identifier.</summary>
    Task UpdateModuleAsync(Guid moduleId, string code, string name, string? description = null, CancellationToken cancellationToken = default);
    /// <summary>Activates or deactivates a module.</summary>
    Task SetModuleActiveAsync(Guid moduleId, bool isActive, CancellationToken cancellationToken = default);

    /// <summary>Creates a permission inside a module.</summary>
    Task<Guid> CreatePermissionAsync(Guid moduleId, string code, string name, string? description = null, CancellationToken cancellationToken = default);
    /// <summary>Updates a permission's code and display metadata while preserving its identifier and module.</summary>
    Task UpdatePermissionAsync(Guid permissionId, string code, string name, string? description = null, CancellationToken cancellationToken = default);
    /// <summary>Activates or deactivates a permission.</summary>
    Task SetPermissionActiveAsync(Guid permissionId, bool isActive, CancellationToken cancellationToken = default);

    /// <summary>Creates a business role inside a module.</summary>
    Task<Guid> CreateRoleAsync(Guid moduleId, string code, string name, string? description = null, CancellationToken cancellationToken = default);
    /// <summary>Updates a role's code and display metadata while preserving its identifier and module.</summary>
    Task UpdateRoleAsync(Guid roleId, string code, string name, string? description = null, CancellationToken cancellationToken = default);
    /// <summary>Activates or deactivates a role.</summary>
    Task SetRoleActiveAsync(Guid roleId, bool isActive, CancellationToken cancellationToken = default);

    /// <summary>Adds a permission to a role in the same module.</summary>
    Task AddPermissionToRoleAsync(Guid roleId, Guid permissionId, CancellationToken cancellationToken = default);
    /// <summary>Removes a permission from a role without deleting either catalog record.</summary>
    Task RemovePermissionFromRoleAsync(Guid roleId, Guid permissionId, CancellationToken cancellationToken = default);
}
