# KUKULCAN.SharedKernel.Auth Architecture

## 1. Purpose

KUKULCAN.SharedKernel.Auth is a reusable .NET 10 class library for internal identity, local and federated authentication, tenant membership, HUMAN context validation, RBAC and identity security auditing. It is not an HTTP host or a product-specific authentication API.

The wider ecosystem relationships are documented in [ECOSYSTEM_ARCHITECTURE.md](ECOSYSTEM_ARCHITECTURE.md). This document focuses on the Auth implementation boundary.

## 2. Responsibilities

Auth owns:

- Internal user and tenant-membership persistence.
- Local password verification.
- Google, Microsoft and Apple federated credential validation and identity resolution.
- Permanent ownership of provider/subject pairs and link-period history.
- HUMAN, SERVICE and SYSTEM persisted actor records.
- HUMAN account lifecycle transitions.
- Module, permission and business-role catalogs.
- Tenant-scoped role assignment, revocation and history.
- Current persisted permission evaluation.
- HUMAN context validation for trusted hosts.
- Identity audit events and Auth-specific persistence invariants.

Auth does not own:

- HTTP endpoints, controllers, routes, middleware or HTTP status mapping.
- Issuance or signing of a product access JWT.
- Product-specific business rules or resource authorization.
- Client-side actor type selection.
- The internal implementation of SharedKernel, SharedKernel.Database, JsonEngine or I18N.

## 3. Dependency boundaries

The Auth project directly references KUKULCAN.SharedKernel and KUKULCAN.SharedKernel.Database. AuthDbContext derives from KukulcanDbContextBase and uses shared abstractions including ITenantContext, IClock and IDomainEventDispatcher.

The Auth project does not directly reference JsonEngine or I18N. HostAuth is planned as a separate ASP.NET Core project that will depend on Auth, never the reverse.

## 4. Main implementation areas

| Area | Main contracts / implementation | Responsibility |
|---|---|---|
| Local authentication | LocalAuthenticationService, ILocalUserStore, IPasswordHasher | Validate local credentials and tenant access |
| Federated authentication | FederatedAuthenticationService, IFederatedAuthenticationProvider, IFederatedCredentialValidator | Validate external credentials and resolve existing internal identity |
| Federated identity management | IAuthFederatedIdentityManagementService | Link/unlink with permanent ownership and history |
| User lifecycle | IAuthUserAdministrationService | Deactivate, reactivate, logically delete and restore HUMAN accounts |
| Actor context | IAuthActorContext, AuthActorEntity | Resolve trusted operation actor |
| Context and authorization | IAuthAuthorizationService | Validate HUMAN context and current RBAC permission |
| Catalog administration | IAuthCatalogAdministrationService | Maintain modules, permissions, roles and relationships |
| Role assignment | IAuthRoleAssignmentService | Grant, query and revoke tenant-scoped assignments |
| Persistence | AuthDbContext and entity configurations | Persist Auth model and enforce invariants |
| Migrations | Provider-specific migration projects | Deploy Auth schema to supported engines |

## 5. Local authentication flow

1. The host supplies the selected tenant through ITenantContext.
2. LocalAuthenticationService validates the request and canonicalizes email.
3. ILocalUserStore resolves the local account.
4. IPasswordHasher verifies the supplied password.
5. Auth checks account eligibility and membership in the active tenant.
6. The result returns the internal identity and all memberships; password hashes are excluded.

The active tenant is a context check, not a filter that destroys other memberships.

## 6. Federated authentication flow

1. The provider adapter validates the external credential.
2. The validator checks the applicable issuer, audience, lifetime, signature, signing key and algorithm policy.
3. The provider subject is extracted from the validated credential.
4. Auth resolves the persisted provider/subject ownership record.
5. Unknown provider/subject pairs are rejected; no user is silently created or linked by email.
6. Auth checks active-tenant membership and returns the internal identity.

Provider identity keys are Google sub, Microsoft tid:oid, and Apple sub.

## 7. Identity linking boundary

The permanent ownership record maps provider + subject to one UserId. Link history records active periods. Unlinking closes a history period; it does not free the provider/subject pair for another account. The service uses a serializable transaction, uniqueness constraints and audit events. The host must enforce its recent-reauthentication policy before exposing link management.

## 8. Actor and user lifecycle

HUMAN actor identifiers equal their UserId. New Auth users receive their corresponding HUMAN actor during persistence. SERVICE actors are independently persisted and must be authenticated by the host. SYSTEM is reserved for internal operations.

Account activation, actor activation and logical deletion are distinct persisted controls. Restoration returns the account in a disabled state.

## 9. Tenant and authorization flow

The host validates its token and establishes trusted UserId and TenantId. Auth then:
- Validates the HUMAN identity with IsHumanContextValidAsync.
- Evaluates the requested permission with IsAuthorizedAsync.
- Reads current persisted assignments, roles and permissions.
- Denies on invalid context or missing permission.
- Propagates cancellation and infrastructure failures.

No positive authorization cache is used. Revocation and expiry affect the next evaluation.

## 10. Consuming-host responsibilities

The host validates JWT signature, issuer, audience, lifetime and required claims; constructs trusted tenant/actor context; calls Auth; maps typed results to HTTP; and protects endpoints. The host must preserve the difference between authentication failure, authorization denial, dependency unavailability and unexpected server failure.

## 11. Further detail

See [JWT_HUMAN_INTEGRATION.md](JWT_HUMAN_INTEGRATION.md), [RBAC_AND_AUTHORIZATION.md](RBAC_AND_AUTHORIZATION.md), [IDENTITY_AND_AUTHENTICATION.md](IDENTITY_AND_AUTHENTICATION.md), [FEDERATED_IDENTITY_MANAGEMENT.md](FEDERATED_IDENTITY_MANAGEMENT.md), and [PUBLIC_API_AND_ERROR_CONTRACTS.md](PUBLIC_API_AND_ERROR_CONTRACTS.md).
