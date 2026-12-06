namespace KUKULCAN.SharedKernel.Auth.Authorization;

/// <summary>Read model for a shared functional module.</summary>
public sealed record AuthModuleCatalogEntry(Guid ModuleId, string Code, string Name, string? Description, bool IsActive);

/// <summary>Read model for a permission in a functional module.</summary>
public sealed record AuthPermissionCatalogEntry(Guid PermissionId, Guid ModuleId, string Code, string Name, string? Description, bool IsActive);

/// <summary>Read model for a business role in a functional module.</summary>
public sealed record AuthBusinessRoleCatalogEntry(Guid RoleId, Guid ModuleId, string Code, string Name, string? Description, bool IsActive);
