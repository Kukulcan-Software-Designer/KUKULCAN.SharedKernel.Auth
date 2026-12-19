# Role-Based Access Control and Authorization

## 1. Purpose

Auth implements tenant-scoped RBAC using persisted modules, permissions, business roles, role-permission relationships, and historical user-role assignments. It is the authoritative source for current permission evaluation.

## 2. Catalog model

| Entity | Scope and responsibility |
|----------------------------------|-----------------------------------------------------------------|
| AuthModuleEntity | Shared functional module |
| AuthPermissionEntity | Atomic permission belonging to exactly one module |
| AuthBusinessRoleEntity | Shared business role belonging to exactly one module |
| AuthBusinessRolePermissionEntity | Relationship between a role and a permission in the same module |
| AuthRoleAssignmentEntity | Historical grant of a role to a user in one tenant |

Catalogs are shared across tenants. The assignment is tenant-scoped. A role is not duplicated for each tenant.

## 3. Code format and normalization

AuthCodeNormalizer.Normalize is the single normalization boundary for module, permission and role codes.

- Length: 1 to 128 characters.
- Allowed characters: ASCII letters, period, underscore.
- Letters are canonicalized to uppercase.
- The regular expression is ^[A-Z]+(?:_[A-Z]+)*(?:\.[A-Z]+(?:_[A-Z]+)*)*$.
- Segments begin with letters.
- Single periods separate segments; underscores separate words within a segment.
- Spaces, digits, accents, hyphens, repeated separators and non-ASCII characters are rejected.
- Codes may be updated through catalog update operations; GUID identifiers remain stable.

## 4. Catalog administration

IAuthCatalogAdministrationService provides queries and administration for modules, permissions, roles and role-permission links.

Implemented operations include:

- List modules and retrieve one module by GUID.
- List permissions and roles for a module.
- List permissions associated with a role.
- Create, update and activate/deactivate modules.
- Create, update and activate/deactivate permissions.
- Create, update and activate/deactivate roles.
- Add or remove a permission relationship for a role.

Queries include inactive entries so administrators can inspect and manage catalog state. Records are deactivated rather than physically deleted. A role can only contain permissions from its own module. Duplicate or missing relationships are rejected through typed authorization exceptions.

## 5. Assignment model

An assignment records:

- AssignmentId (new GUID for each grant).
- UserId, TenantId and RoleId.
- AssignedByActorId and AssignedAtUtc.
- Optional AssignmentReason.
- Optional ExpiresAtUtc.
- Optional RevokedByActorId, RevokedAtUtc and RevocationReason.

Rules:

1. The target user must have a persisted membership in the assignment tenant.
2. The requested role and its module must be active.
3. The requested tenant must match the trusted ITenantContext.
4. The assigning actor must be resolved from IAuthActorContext and persisted state.
5. A HUMAN actor must be active, belong to the tenant, and hold AUTH.ROLE_ASSIGNMENT.ASSIGN.
6. A HUMAN actor may delegate only permissions it currently possesses.
7. A SERVICE actor is accepted only when the host has authenticated it and populated trusted actor context.
8. SYSTEM is not accepted as an interactive assignment administrator.
9. Revocation is logical and records actor and UTC timestamp.
10. A revoked assignment is never reactivated; a later grant creates a new GUID and history row.

## 6. Uniqueness and expiry

At most one non-revoked assignment may exist for a given UserId/TenantId/RoleId tuple. Expiry does not release this uniqueness. An expired but not revoked assignment remains historical and must be explicitly revoked before a new grant of the same role can be created.

Expiration is evaluated at authorization time using IClock.UtcNow. At the exact instant ExpiresAtUtc is reached, the assignment is no longer effective. No scheduled job is required to change its persisted state.

## 7. Permission evaluation

The public contract is:

    Task<bool> IsAuthorizedAsync(
        Guid userId,
        Guid tenantId,
        string moduleCode,
        string permissionCode,
        CancellationToken cancellationToken = default);

The service:

1. Validates non-empty user and tenant identifiers.
2. Normalizes and validates module and permission codes.
3. Requires the requested tenant to match ITenantContext.
4. Requires an active, non-deleted user and active associated actor.
5. Requires a persisted membership in the tenant.
6. Reads current role assignments for that user and tenant.
7. Excludes revoked and expired assignments.
8. Requires active role, active module and active permission.
9. Requires the requested permission to belong to the requested module.
10. Returns true if at least one effective role grants the permission; otherwise returns false.

The effective permission set is the union of permissions granted by all active and unexpired roles. There is no explicit deny precedence, direct-permission grant, or role inheritance in the approved model.

There is no positive authorization cache. A revocation, deactivation, or expiry is reflected by the next evaluation. Database and cancellation failures propagate; they are not converted into a positive authorization result.

## 8. Administrative permission catalog

The AUTH module is seeded with administrative permissions for catalog and assignment management, including:

- AUTH.MODULE.MANAGE
- AUTH.PERMISSION.MANAGE
- AUTH.ROLE.MANAGE
- AUTH.ROLE_ASSIGNMENT.READ
- AUTH.ROLE_ASSIGNMENT.ASSIGN
- AUTH.ROLE_ASSIGNMENT.REVOKE

The AUTH.ADMIN role is seeded as a catalog role but is not automatically assigned to users. Administrative access must be explicitly granted under the persisted rules.

User lifecycle permissions are separate:

- AUTH.USERS.MANAGE
- AUTH.USERS.RESTORE

## 9. Public service contracts

IAuthRoleAssignmentService exposes assignment history, grant and revocation:

- GetAssignmentsAsync(userId)
- AssignRoleAsync(userId, tenantId, roleId, expiresAtUtc, reason)
- RevokeRoleAsync(assignmentId, reason)

The assignment history query is scoped to the current tenant. HUMAN readers require AUTH.ROLE_ASSIGNMENT.READ. Grant and revoke operations validate the persisted actor and current permission before changing state.

## 10. Error contract

Ordinary permission denial returns false from IsAuthorizedAsync. Invalid identifiers or malformed codes raise argument exceptions. Cancellation and infrastructure failures propagate.

Administrative operations use typed exceptions for tenant mismatch, unavailable actor, denied authorization, missing membership, unavailable role, missing assignment, already revoked assignment, unavailable catalog item, cross-module relationship, duplicate relationship and missing relationship.

## 11. Persistence invariants

Database constraints reinforce the service rules:

- Composite foreign keys tie role assignments to user/tenant membership.
- Role-permission relationships are restricted to a single module.
- Filtered or generated-column unique indexes enforce one non-revoked assignment per tuple.
- Revocation actor and timestamp are paired.
- UTC instants are persisted consistently.
- Historical rows are protected from physical deletion and mutation by provider-specific protections documented in IMMUTABILITY.md.

## 12. Host integration

The host validates the authenticated identity and trusted tenant before invoking Auth. It must not authorize from role or permission claims supplied by the client. A JWT is an identity/context carrier; the current RBAC decision is made from persisted Auth state.
