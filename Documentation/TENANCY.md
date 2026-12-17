# Tenancy

## 1. Purpose

Auth uses the tenant as an explicit authorization and persistence boundary. A user may belong to multiple tenants; the active tenant is selected by the consuming host and represented by the shared ITenantContext.

## 2. Membership model

AuthTenantMembershipEntity represents the persisted relationship between AuthUserEntity.UserId and TenantId. Role assignments reference this relationship so a role cannot be granted to a user in a tenant to which the user does not belong.

Membership is authoritative persisted state. A tenant identifier supplied by a client is not sufficient proof of membership.

## 3. Authentication contract

Local and federated authentication resolve the internal UserId and preserve the complete membership collection. Auth checks that the user belongs to the active ITenantContext tenant. If not, the authentication result is Auth.NoTenantAccess.

The selected tenant does not replace the other memberships. A user may switch tenant only through a new trusted tenant context and a fresh membership check.

## 4. HUMAN context validation

IAuthAuthorizationService.IsHumanContextValidAsync(userId, tenantId) verifies:

- Both GUIDs are non-empty.
- tenantId equals ITenantContext.TenantId.
- The user exists, is active and is not logically deleted.
- A persisted actor exists, is HUMAN and active.
- ActorId and actor.UserId both equal userId.
- The user has a persisted membership in tenantId.

An ordinary invalid context returns false. Empty identifiers are argument errors. Cancellation and database failures propagate.

## 5. RBAC tenant isolation

Role assignments are scoped by UserId + TenantId + RoleId. Authorization filters assignments by both UserId and TenantId. Assignments from another tenant never contribute permissions.

The assignment service also requires the target user's membership in the current tenant. The supplied tenant must match ITenantContext. Human administrative actors must themselves belong to the current tenant.

## 6. Tenant query filters and shared persistence

AuthDbContext inherits the shared tenant-aware persistence pipeline from KukulcanDbContextBase. The exact filter and bypass semantics are governed by KUKULCAN.SharedKernel.Database; Auth adds its own explicit tenant predicates to security-sensitive operations.

Consumers must not bypass tenant filters or substitute an untrusted tenant context for protected operations.

## 7. Tenant switching

A tenant switch establishes a new authenticated context. The host must validate membership in the destination tenant, establish a new ITenantContext, and validate the HUMAN context before evaluating permissions. The old tenant's assignments and permissions must not be reused.

## 8. Failure behavior

Tenant mismatch and missing membership result in a denial/invalid context. Infrastructure failures remain distinguishable and propagate to the host. The host must not turn an unavailable Auth database into a successful context or authorization decision.

## 9. Testing

Tenant tests cover:
- Users with multiple memberships.
- Missing membership and wrong tenant.
- Tenant context mismatch.
- Cross-tenant assignment isolation.
- Cross-tenant authorization denial.
- Tenant switching and current-context revalidation.
- HUMAN actor and user state checks.
- Cancellation and provider failures.

See [JWT_HUMAN_INTEGRATION.md](JWT_HUMAN_INTEGRATION.md) and [RBAC_AND_AUTHORIZATION.md](RBAC_AND_AUTHORIZATION.md).
