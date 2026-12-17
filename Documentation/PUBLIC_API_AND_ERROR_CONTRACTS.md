# Public API and Error Contracts

## 1. Purpose

This document indexes the public service contracts that consumers integrate with. Exact signatures in the compiled package and XML documentation remain authoritative for a released package; the signatures below summarize the current source contracts.

## 2. Authentication contracts

Controlled authentication Result failures currently include:
- Auth.InvalidCredentials.
- Auth.NoTenantAccess.
- Auth.UnsupportedFederatedProvider.
- Auth.FederatedIdentityNotLinked.
- Auth.FederatedProviderMismatch.

The host may map selected failures to a generic public response to prevent account enumeration, but internal classification must remain available for safe diagnostics.

### Local authentication

- LocalAuthenticationRequest: Email and Password.
- ILocalUserStore: resolves a local account by canonical email.
- IPasswordHasher: Hash(password) and Verify(password, passwordHash).
- LocalAuthenticationService.AuthenticateAsync(request, cancellationToken): returns a shared Result containing AuthenticatedUser on success or a controlled authentication failure.

AuthenticatedUser contains the internal identity and complete tenant memberships. It does not expose PasswordHash.

### Federated authentication

- FederatedAuthenticationRequest: Provider and Credential.
- FederatedIdentity: Provider, stable Subject and optional Email.
- IFederatedCredentialValidator: provider credential validation contract.
- IFederatedAuthenticationProvider: provider-level authentication contract.
- IFederatedUserStore: resolves an internal user by persisted provider/subject association.
- FederatedAuthenticationService.AuthenticateAsync(request, cancellationToken): validates the credential, resolves the existing internal identity and enforces active-tenant membership.

Provider adapters are implemented for Google, Microsoft and Apple.

## 3. Federated identity management

IAuthFederatedIdentityManagementService:

    Task<Guid> LinkAsync(
        FederatedAuthenticationRequest request,
        CancellationToken cancellationToken = default);

    Task UnlinkAsync(
        Guid linkId,
        CancellationToken cancellationToken = default);

Requires a trusted authenticated HUMAN actor supplied through IAuthActorContext. Link returns a new history LinkId. Unlink is logical and preserves the ownership and history records.

Typed failures include AuthActorUnavailableException, AuthFederatedIdentityUnavailableException, AuthFederatedIdentityConflictException, and AuthFederatedIdentityLastAuthenticationMethodException.

## 4. User lifecycle

IAuthUserAdministrationService:

    Task DeactivateAsync(Guid userId, string? reason = null, CancellationToken cancellationToken = default);
    Task ReactivateAsync(Guid userId, string? reason = null, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid userId, string? reason = null, CancellationToken cancellationToken = default);
    Task RestoreAsync(Guid userId, string? reason = null, CancellationToken cancellationToken = default);

The service performs logical lifecycle transitions and retains identity history. Restoration is a separately authorized operation.

## 5. Actor context

IAuthActorContext exposes:

    Guid ActorId { get; }

The host must resolve this value from trusted authenticated state. For HUMAN, ActorId equals UserId. For SERVICE, it identifies the persisted SERVICE actor. The value must never be copied directly from untrusted request data.

## 6. HUMAN context and authorization

IAuthAuthorizationService exposes:

    Task<bool> IsHumanContextValidAsync(
        Guid userId,
        Guid tenantId,
        CancellationToken cancellationToken = default);

    Task<bool> IsAuthorizedAsync(
        Guid userId,
        Guid tenantId,
        string moduleCode,
        string permissionCode,
        CancellationToken cancellationToken = default);

The first validates the persisted HUMAN identity and tenant context. The second evaluates the current persisted RBAC permission. They are separate checks and neither issues nor validates JWTs.

## 7. Catalog administration

IAuthCatalogAdministrationService exposes the following query operations:
- GetModulesAsync(): all modules, including inactive entries.
- GetModuleAsync(moduleId): one module by stable GUID.
- GetPermissionsAsync(moduleId): permissions for a module, including inactive entries.
- GetRolesAsync(moduleId): roles for a module, including inactive entries.
- GetRolePermissionsAsync(roleId): permissions related to a role, including inactive entries.

Administration operations:
- CreateModuleAsync(code, name, description).
- UpdateModuleAsync(moduleId, code, name, description).
- SetModuleActiveAsync(moduleId, isActive).
- CreatePermissionAsync(moduleId, code, name, description).
- UpdatePermissionAsync(permissionId, code, name, description).
- SetPermissionActiveAsync(permissionId, isActive).
- CreateRoleAsync(moduleId, code, name, description).
- UpdateRoleAsync(roleId, code, name, description).
- SetRoleActiveAsync(roleId, isActive).
- AddPermissionToRoleAsync(roleId, permissionId).
- RemovePermissionFromRoleAsync(roleId, permissionId).

Catalog query results are immutable records: AuthModuleCatalogEntry, AuthPermissionCatalogEntry and AuthBusinessRoleCatalogEntry. Updates preserve GUID identifiers. Codes are normalized centrally. A role-permission relationship must remain within one module. Catalog rows are deactivated, not physically deleted.

## 8. Role assignment administration

IAuthRoleAssignmentService:

    Task<IReadOnlyList<AuthRoleAssignmentEntry>> GetAssignmentsAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<Guid> AssignRoleAsync(
        Guid userId,
        Guid tenantId,
        Guid roleId,
        DateTimeOffset? expiresAtUtc = null,
        string? reason = null,
        CancellationToken cancellationToken = default);

    Task RevokeRoleAsync(
        Guid assignmentId,
        string? reason = null,
        CancellationToken cancellationToken = default);

History queries are scoped to the current tenant. Assignment and revocation operations resolve the actor from trusted context and enforce the corresponding administrative permissions and delegation rules.

## 9. Persistence contract

AuthDbContext derives from KukulcanDbContextBase and exposes DbSets for:

- Users and tenant memberships.
- Federated identities and federated link history.
- Modules, permissions, business roles and role-permission relationships.
- Role assignments.
- Audit actors and identity audit events.

The context normalizes email and catalog codes, creates the corresponding HUMAN actor for new users, and enforces append-only identity audit and federated ownership/link-history invariants before SaveChanges.

## 10. Error and cancellation principles

Controlled authentication Result codes include:
- Auth.InvalidCredentials.
- Auth.NoTenantAccess.
- Auth.UnsupportedFederatedProvider.
- Auth.FederatedIdentityNotLinked.
- Auth.FederatedProviderMismatch.

Authorization and catalog operations expose the AuthAuthorizationException family:
- AuthTenantContextMismatchException.
- AuthActorUnavailableException.
- AuthAuthorizationDeniedException.
- AuthTenantMembershipException.
- AuthRoleUnavailableException.
- AuthRoleAssignmentUnavailableException.
- AuthRoleAssignmentAlreadyRevokedException.
- AuthCatalogItemUnavailableException.
- AuthCatalogModuleMismatchException.
- AuthCatalogRelationshipAlreadyExistsException.
- AuthCatalogRelationshipUnavailableException.

Federated identity management exposes AuthFederatedIdentityManagementException and its specific failures:
- AuthFederatedIdentityConflictException.
- AuthFederatedIdentityUnavailableException.
- AuthFederatedIdentityLastAuthenticationMethodException.

User lifecycle operations expose:
- AuthUserLifecycleConflictException.
- AuthUserLifecycleUnavailableException.

General principles:
- Invalid required identifiers and malformed codes are argument errors.
- Ordinary authorization denial is false from IsAuthorizedAsync.
- Authentication result failures remain controlled Result values.
- Cancellation is propagated.
- Database/infrastructure errors are not converted into successful authentication or authorization.
- HTTP status mapping is the responsibility of the consuming host.

Consumers should catch only the documented exception families they can safely handle. Unexpected infrastructure failures must remain observable to the host's error handling and monitoring.
