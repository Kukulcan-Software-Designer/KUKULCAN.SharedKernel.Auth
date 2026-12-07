using KUKULCAN.SharedKernel.Auth.Entities;
using KUKULCAN.SharedKernel.Auth.Persistence;
using KUKULCAN.SharedKernel.Database.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace KUKULCAN.SharedKernel.Auth.Authorization;

/// <summary>Administrates shared authorization catalogs using an authenticated audit actor.</summary>
public sealed class AuthCatalogAdministrationService : IAuthCatalogAdministrationService
{
    private const string AuthModuleCode = "AUTH";
    private const string ModuleManagePermission = "AUTH.MODULE.MANAGE";
    private const string PermissionManagePermission = "AUTH.PERMISSION.MANAGE";
    private const string RoleManagePermission = "AUTH.ROLE.MANAGE";
    private const int MaximumNameLength = 200;
    private const int MaximumDescriptionLength = 1000;

    private readonly AuthDbContext _dbContext;
    private readonly ITenantContext _tenantContext;
    private readonly IAuthActorContext _actorContext;
    private readonly IAuthAuthorizationService _authorizationService;

    /// <summary>Initializes the catalog administration service.</summary>
    public AuthCatalogAdministrationService(
        AuthDbContext dbContext,
        ITenantContext tenantContext,
        IAuthActorContext actorContext,
        IAuthAuthorizationService authorizationService)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(tenantContext);
        ArgumentNullException.ThrowIfNull(actorContext);
        ArgumentNullException.ThrowIfNull(authorizationService);
        _dbContext = dbContext;
        _tenantContext = tenantContext;
        _actorContext = actorContext;
        _authorizationService = authorizationService;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AuthModuleCatalogEntry>> GetModulesAsync(CancellationToken cancellationToken = default)
    {
        await AuthorizeAsync(ModuleManagePermission, cancellationToken).ConfigureAwait(false);
        return await _dbContext.Modules.AsNoTracking()
            .OrderBy(value => value.Code)
            .Select(value => new AuthModuleCatalogEntry(value.ModuleId, value.Code, value.Name, value.Description, value.IsActive))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<AuthModuleCatalogEntry> GetModuleAsync(Guid moduleId, CancellationToken cancellationToken = default)
    {
        ValidateIdentifier(moduleId, nameof(moduleId));
        await AuthorizeAsync(ModuleManagePermission, cancellationToken).ConfigureAwait(false);
        return await _dbContext.Modules.AsNoTracking()
            .Where(value => value.ModuleId == moduleId)
            .Select(value => new AuthModuleCatalogEntry(value.ModuleId, value.Code, value.Name, value.Description, value.IsActive))
            .SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false)
            ?? throw new AuthCatalogItemUnavailableException("module");
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AuthPermissionCatalogEntry>> GetPermissionsAsync(Guid moduleId, CancellationToken cancellationToken = default)
    {
        ValidateIdentifier(moduleId, nameof(moduleId));
        await AuthorizeAsync(PermissionManagePermission, cancellationToken).ConfigureAwait(false);
        if (!await _dbContext.Modules.AsNoTracking().AnyAsync(value => value.ModuleId == moduleId, cancellationToken).ConfigureAwait(false))
            throw new AuthCatalogItemUnavailableException("module");
        return await _dbContext.Permissions.AsNoTracking()
            .Where(value => value.ModuleId == moduleId)
            .OrderBy(value => value.Code)
            .Select(value => new AuthPermissionCatalogEntry(value.PermissionId, value.ModuleId, value.Code, value.Name, value.Description, value.IsActive))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AuthBusinessRoleCatalogEntry>> GetRolesAsync(Guid moduleId, CancellationToken cancellationToken = default)
    {
        ValidateIdentifier(moduleId, nameof(moduleId));
        await AuthorizeAsync(RoleManagePermission, cancellationToken).ConfigureAwait(false);
        if (!await _dbContext.Modules.AsNoTracking().AnyAsync(value => value.ModuleId == moduleId, cancellationToken).ConfigureAwait(false))
            throw new AuthCatalogItemUnavailableException("module");
        return await _dbContext.BusinessRoles.AsNoTracking()
            .Where(value => value.ModuleId == moduleId)
            .OrderBy(value => value.Code)
            .Select(value => new AuthBusinessRoleCatalogEntry(value.RoleId, value.ModuleId, value.Code, value.Name, value.Description, value.IsActive))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AuthPermissionCatalogEntry>> GetRolePermissionsAsync(Guid roleId, CancellationToken cancellationToken = default)
    {
        ValidateIdentifier(roleId, nameof(roleId));
        await AuthorizeAsync(RoleManagePermission, cancellationToken).ConfigureAwait(false);
        if (!await _dbContext.BusinessRoles.AsNoTracking().AnyAsync(value => value.RoleId == roleId, cancellationToken).ConfigureAwait(false))
            throw new AuthCatalogItemUnavailableException("role");
        return await _dbContext.BusinessRolePermissions.AsNoTracking()
            .Where(value => value.RoleId == roleId)
            .OrderBy(value => value.Permission.Code)
            .Select(value => new AuthPermissionCatalogEntry(
                value.Permission.PermissionId,
                value.Permission.ModuleId,
                value.Permission.Code,
                value.Permission.Name,
                value.Permission.Description,
                value.Permission.IsActive))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<Guid> CreateModuleAsync(string code, string name, string? description = null, CancellationToken cancellationToken = default)
    {
        var canonicalCode = AuthCodeNormalizer.Normalize(code);
        ValidateDisplayFields(name, description);
        await AuthorizeAsync(ModuleManagePermission, cancellationToken).ConfigureAwait(false);
        var id = Guid.NewGuid();
        _dbContext.Modules.Add(new AuthModuleEntity { ModuleId = id, Code = canonicalCode, Name = name.Trim(), Description = NormalizeDescription(description), IsActive = true });
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return id;
    }

    /// <inheritdoc />
    public async Task UpdateModuleAsync(Guid moduleId, string code, string name, string? description = null, CancellationToken cancellationToken = default)
    {
        ValidateIdentifier(moduleId, nameof(moduleId));
        var canonicalCode = AuthCodeNormalizer.Normalize(code);
        ValidateDisplayFields(name, description);
        await AuthorizeAsync(ModuleManagePermission, cancellationToken).ConfigureAwait(false);
        var module = await _dbContext.Modules.SingleOrDefaultAsync(value => value.ModuleId == moduleId, cancellationToken).ConfigureAwait(false)
            ?? throw new AuthCatalogItemUnavailableException("module");
        module.Code = canonicalCode;
        module.Name = name.Trim();
        module.Description = NormalizeDescription(description);
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task SetModuleActiveAsync(Guid moduleId, bool isActive, CancellationToken cancellationToken = default)
    {
        ValidateIdentifier(moduleId, nameof(moduleId));
        await AuthorizeAsync(ModuleManagePermission, cancellationToken).ConfigureAwait(false);
        var module = await _dbContext.Modules.SingleOrDefaultAsync(value => value.ModuleId == moduleId, cancellationToken).ConfigureAwait(false)
            ?? throw new AuthCatalogItemUnavailableException("module");
        module.IsActive = isActive;
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<Guid> CreatePermissionAsync(Guid moduleId, string code, string name, string? description = null, CancellationToken cancellationToken = default)
    {
        ValidateIdentifier(moduleId, nameof(moduleId));
        var canonicalCode = AuthCodeNormalizer.Normalize(code);
        ValidateDisplayFields(name, description);
        await AuthorizeAsync(PermissionManagePermission, cancellationToken).ConfigureAwait(false);
        if (!await _dbContext.Modules.AnyAsync(value => value.ModuleId == moduleId, cancellationToken).ConfigureAwait(false))
            throw new AuthCatalogItemUnavailableException("module");
        var id = Guid.NewGuid();
        _dbContext.Permissions.Add(new AuthPermissionEntity { PermissionId = id, ModuleId = moduleId, Code = canonicalCode, Name = name.Trim(), Description = NormalizeDescription(description), IsActive = true });
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return id;
    }

    /// <inheritdoc />
    public async Task UpdatePermissionAsync(Guid permissionId, string code, string name, string? description = null, CancellationToken cancellationToken = default)
    {
        ValidateIdentifier(permissionId, nameof(permissionId));
        var canonicalCode = AuthCodeNormalizer.Normalize(code);
        ValidateDisplayFields(name, description);
        await AuthorizeAsync(PermissionManagePermission, cancellationToken).ConfigureAwait(false);
        var permission = await _dbContext.Permissions.SingleOrDefaultAsync(value => value.PermissionId == permissionId, cancellationToken).ConfigureAwait(false)
            ?? throw new AuthCatalogItemUnavailableException("permission");
        permission.Code = canonicalCode;
        permission.Name = name.Trim();
        permission.Description = NormalizeDescription(description);
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task SetPermissionActiveAsync(Guid permissionId, bool isActive, CancellationToken cancellationToken = default)
    {
        ValidateIdentifier(permissionId, nameof(permissionId));
        await AuthorizeAsync(PermissionManagePermission, cancellationToken).ConfigureAwait(false);
        var permission = await _dbContext.Permissions.SingleOrDefaultAsync(value => value.PermissionId == permissionId, cancellationToken).ConfigureAwait(false)
            ?? throw new AuthCatalogItemUnavailableException("permission");
        permission.IsActive = isActive;
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<Guid> CreateRoleAsync(Guid moduleId, string code, string name, string? description = null, CancellationToken cancellationToken = default)
    {
        ValidateIdentifier(moduleId, nameof(moduleId));
        var canonicalCode = AuthCodeNormalizer.Normalize(code);
        ValidateDisplayFields(name, description);
        await AuthorizeAsync(RoleManagePermission, cancellationToken).ConfigureAwait(false);
        if (!await _dbContext.Modules.AnyAsync(value => value.ModuleId == moduleId, cancellationToken).ConfigureAwait(false))
            throw new AuthCatalogItemUnavailableException("module");
        var id = Guid.NewGuid();
        _dbContext.BusinessRoles.Add(new AuthBusinessRoleEntity { RoleId = id, ModuleId = moduleId, Code = canonicalCode, Name = name.Trim(), Description = NormalizeDescription(description), IsActive = true });
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return id;
    }

    /// <inheritdoc />
    public async Task UpdateRoleAsync(Guid roleId, string code, string name, string? description = null, CancellationToken cancellationToken = default)
    {
        ValidateIdentifier(roleId, nameof(roleId));
        var canonicalCode = AuthCodeNormalizer.Normalize(code);
        ValidateDisplayFields(name, description);
        await AuthorizeAsync(RoleManagePermission, cancellationToken).ConfigureAwait(false);
        var role = await _dbContext.BusinessRoles.SingleOrDefaultAsync(value => value.RoleId == roleId, cancellationToken).ConfigureAwait(false)
            ?? throw new AuthCatalogItemUnavailableException("role");
        role.Code = canonicalCode;
        role.Name = name.Trim();
        role.Description = NormalizeDescription(description);
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task SetRoleActiveAsync(Guid roleId, bool isActive, CancellationToken cancellationToken = default)
    {
        ValidateIdentifier(roleId, nameof(roleId));
        await AuthorizeAsync(RoleManagePermission, cancellationToken).ConfigureAwait(false);
        var role = await _dbContext.BusinessRoles.SingleOrDefaultAsync(value => value.RoleId == roleId, cancellationToken).ConfigureAwait(false)
            ?? throw new AuthCatalogItemUnavailableException("role");
        role.IsActive = isActive;
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task AddPermissionToRoleAsync(Guid roleId, Guid permissionId, CancellationToken cancellationToken = default)
    {
        ValidateIdentifier(roleId, nameof(roleId));
        ValidateIdentifier(permissionId, nameof(permissionId));
        await AuthorizeAsync(RoleManagePermission, cancellationToken).ConfigureAwait(false);
        var role = await _dbContext.BusinessRoles.AsNoTracking().SingleOrDefaultAsync(value => value.RoleId == roleId, cancellationToken).ConfigureAwait(false)
            ?? throw new AuthCatalogItemUnavailableException("role");
        var permission = await _dbContext.Permissions.AsNoTracking().SingleOrDefaultAsync(value => value.PermissionId == permissionId, cancellationToken).ConfigureAwait(false)
            ?? throw new AuthCatalogItemUnavailableException("permission");
        if (role.ModuleId != permission.ModuleId)
            throw new AuthCatalogModuleMismatchException();
        if (await _dbContext.BusinessRolePermissions.AnyAsync(value => value.RoleId == roleId && value.PermissionId == permissionId, cancellationToken).ConfigureAwait(false))
            throw new AuthCatalogRelationshipAlreadyExistsException();
        _dbContext.BusinessRolePermissions.Add(new AuthBusinessRolePermissionEntity { RoleId = roleId, PermissionId = permissionId, ModuleId = role.ModuleId });
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task RemovePermissionFromRoleAsync(Guid roleId, Guid permissionId, CancellationToken cancellationToken = default)
    {
        ValidateIdentifier(roleId, nameof(roleId));
        ValidateIdentifier(permissionId, nameof(permissionId));
        await AuthorizeAsync(RoleManagePermission, cancellationToken).ConfigureAwait(false);
        var link = await _dbContext.BusinessRolePermissions.SingleOrDefaultAsync(value => value.RoleId == roleId && value.PermissionId == permissionId, cancellationToken).ConfigureAwait(false)
            ?? throw new AuthCatalogRelationshipUnavailableException();
        _dbContext.BusinessRolePermissions.Remove(link);
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task AuthorizeAsync(string requiredPermission, CancellationToken cancellationToken)
    {
        var actorId = _actorContext.ActorId;
        ValidateIdentifier(actorId, nameof(IAuthActorContext.ActorId));
        var actor = await _dbContext.Actors.AsNoTracking().SingleOrDefaultAsync(value => value.ActorId == actorId, cancellationToken).ConfigureAwait(false);
        if (actor is null || !actor.IsActive || actor.ActorType == AuthActorType.System)
            throw new AuthActorUnavailableException();
        if (actor.ActorType == AuthActorType.Service)
            return;
        if (actor.UserId is null || actor.ActorId != actor.UserId.Value || _tenantContext.TenantId == Guid.Empty)
            throw new AuthActorUnavailableException();
        var belongsToTenant = await _dbContext.TenantMemberships.AsNoTracking().AnyAsync(
            value => value.UserId == actor.UserId && value.TenantId == _tenantContext.TenantId,
            cancellationToken).ConfigureAwait(false);
        if (!belongsToTenant)
            throw new AuthAuthorizationDeniedException("The human actor does not belong to the current tenant.");
        if (!await _authorizationService.IsAuthorizedAsync(actor.UserId.Value, _tenantContext.TenantId, AuthModuleCode, requiredPermission, cancellationToken).ConfigureAwait(false))
            throw new AuthAuthorizationDeniedException($"The actor does not have '{requiredPermission}' in the current tenant.");
    }

    private static void ValidateIdentifier(Guid value, string parameterName)
    {
        if (value == Guid.Empty)
            throw new ArgumentException("The identifier cannot be empty.", parameterName);
    }

    private static void ValidateDisplayFields(string name, string? description)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (name.Trim().Length > MaximumNameLength)
            throw new ArgumentException($"A catalog name cannot exceed {MaximumNameLength} characters.", nameof(name));
        if (description?.Length > MaximumDescriptionLength)
            throw new ArgumentException($"A catalog description cannot exceed {MaximumDescriptionLength} characters.", nameof(description));
    }

    private static string? NormalizeDescription(string? description)
        => string.IsNullOrWhiteSpace(description) ? null : description.Trim();
}
