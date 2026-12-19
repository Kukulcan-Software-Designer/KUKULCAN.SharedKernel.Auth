# HostAuth Internal Contracts — Issue #83

**Status:** Approved contract baseline; declarative ports and API-shape contract tests implemented.
**Milestone:** M0 — Technical Foundation
**Issue:** [#83 — Define internal contracts between HostAuth and HostAuth.Hosting](https://github.com/Kukulcan-Software-Designer/KUKULCAN.SharedKernel.Auth/issues/83)
**Baseline:** `Develop-2` after PR #113 (`c5644f297a3161751e38240186df39b6c93b982e`)

## 1. Purpose and scope

This document defines the approved internal boundary between the HostAuth executable and the reusable HostAuth.Hosting integration library. It maps the responsibilities and dependencies needed for the initial local-authentication / HUMAN-token flow.

This issue establishes the approved internal contract declarations and their API-shape tests. It does not add endpoints, middleware, JWT issuance/validation behavior, dependency-injection registrations, public Auth APIs, database objects or migrations. Runtime orchestration is implemented and tested in its dedicated follow-up issues.

The approved constraints carried into this design are:

- Local credentials only. Federated authentication is out of scope and remains removed.
- HUMAN is the only initial token profile. Do not reopen JWT-T01 through JWT-T11.
- Auth remains the persisted authority for users, local credentials, HUMAN actors, tenant memberships and RBAC.
- The user selects a tenant before submitting local credentials. The pre-authentication selector lists all tenants present in the authoritative tenant catalog; it is not restricted to the eventual user's Auth memberships.
- A selected tenant is a requested context, not proof of access. Auth must validate membership in that exact tenant.
- The issued HUMAN token is bound to the selected tenant. No automatic tenant substitution or tenant switching inside an existing token.
- No refresh tokens or advanced session management in this initial flow.
- No changes to Auth public contracts or existing migration files.

## 2. Component and ownership map

| Component | Owns | Consumes | Must not own |
|---|---|---|---|
| `KUKULCAN.SharedKernel.Auth` | Persisted user and actor identity, password verification, membership checks, RBAC and audit rules | `ITenantContext`, `IClock`, Auth persistence infrastructure | HTTP, JWT issuance/validation, tenant catalog, product-specific configuration |
| `KUKULCAN.SharedKernel.HostAuth.Hosting` | Reusable ASP.NET Core integration, login/context orchestration, HTTP-independent HostAuth ports and options contracts | Auth public services, shared database abstractions, host-supplied tenant catalog and token-signing capabilities | Tenant master data, secret storage, product-specific tenant schema or Auth persistence |
| `KUKULCAN.SharedKernel.HostAuth` | Executable composition root, environment-specific configuration, concrete adapters and application startup | HostAuth.Hosting, Auth, configured infrastructure | A second user/membership/RBAC store |
| Consuming product / tenant system | Authoritative tenant catalog and tenant lifecycle; product-specific tenant metadata | HostAuth integration | Duplicating Auth user membership or RBAC authority |
| Secret/configuration infrastructure | Protected signing-key material and deployment configuration | Host-provided key/configuration adapter | Exposing secret material through public endpoints, logs or source control |

Dependency direction:

```text
HostAuth executable / consuming host
  ├── configures HostAuth.Hosting
  ├── supplies tenant-catalog adapter
  ├── supplies protected signing-key capability
  └── composes Auth + shared database infrastructure
          │
          ▼
HostAuth.Hosting
  ├── calls Auth local authentication
  ├── establishes scoped tenant / actor context
  ├── validates HUMAN context and current permissions through Auth
  └── delegates token creation to the configured issuer
          │
          ▼
KUKULCAN.SharedKernel.Auth (NuGet 2.0.0)
  └── persists and evaluates identity, membership and RBAC
```

Auth must never reference HostAuth or HostAuth.Hosting. The existing project graph remains unchanged: HostAuth references HostAuth.Hosting, and HostAuth.Hosting consumes Auth NuGet `2.0.0`.

## 3. Tenant catalog and tenant selection

### 3.1 Ownership

Auth does not own a tenant catalog or a `Tenants` table. `AuthTenantMembershipEntity.TenantId` refers to an identifier owned by the consuming application. The authoritative catalog therefore belongs to the consuming product / tenant system, and HostAuth.Hosting consumes it through a host-supplied adapter.

### 3.2 Approved internal contract:

```csharp
public interface IHostAuthTenantCatalog
{
    Task<IReadOnlyList<HostAuthTenantDescriptor>> GetAllAsync(
        CancellationToken cancellationToken = default);

    Task<HostAuthTenantDescriptor?> GetByIdAsync(
        Guid tenantId,
        CancellationToken cancellationToken = default);
}

public sealed record HostAuthTenantDescriptor(
    Guid TenantId,
    string DisplayName);
```

The contract is intentionally minimal: stable tenant ID and safe display name. It must not expose connection strings, credentials, internal database routing details or unrelated tenant metadata.

`GetAllAsync` is a pre-authentication operation and returns only active/selectable tenant records from the authoritative catalog for the current product deployment. It must not filter by the unauthenticated caller's Auth memberships, because the caller has not yet been identified. The catalog owner/adapter excludes inactive or suspended, soft-deleted or hard-deleted, internal/administrative-only, and cross-product tenants. An active/selectable tenant is included even if it currently has no Auth users or memberships. The adapter returns only the minimal `TenantId` and `DisplayName` descriptor; the visibility decision is recorded in `HOSTAUTH_TENANT_CATALOG_VISIBILITY.md`.

`GetByIdAsync` rechecks a submitted selection against the current catalog. A tenant ID supplied by the client is never accepted merely because it is a valid GUID or was present in an earlier listing.

### 3.3 Login ordering and trust transition

1. HostAuth.Hosting obtains the tenant list from `IHostAuthTenantCatalog` before credential submission.
2. The user selects one tenant and submits its ID with the local credentials.
3. HostAuth.Hosting confirms that the selected tenant still exists in the authoritative catalog.
4. The selected ID initializes the request-scoped `ITenantContext` implementation. At this stage it is only a requested tenant context, not an authenticated or authorized identity.
5. Auth `LocalAuthenticationService.AuthenticateAsync` validates the local credentials and evaluates membership using the selected tenant context. The Auth database tenant filter and persisted membership checks are authoritative; a tenant selection alone grants no access.
6. If Auth returns `Auth.NoTenantAccess` or invalid credentials, token issuance stops. HostAuth must not select another tenant automatically.
7. Before issuing a HUMAN token, HostAuth calls `IAuthAuthorizationService.IsHumanContextValidAsync(UserId, selectedTenantId, cancellationToken)` to verify the persisted HUMAN actor, account and membership contract.
8. The token is issued for that one selected tenant only.

The tenant listing is necessarily reachable before authentication. It must return only the minimal public descriptor and be protected by the host's approved pre-authentication abuse/rate-limiting policy. This document does not define the route or rate-limit values.

## 4. Local authentication boundary

HostAuth.Hosting should call the existing Auth public contract directly; it must not create a parallel credential store or password-verification implementation.

| Auth contract | HostAuth.Hosting use |
|---|---|
| `LocalAuthenticationService` | Executes local credential authentication |
| `LocalAuthenticationRequest` | Carries email and password |
| `AuthenticatedUser` | Supplies internal `UserId`, canonical email and tenant membership information after success |
| `IPasswordHasher` / `LocalUserStore` | Auth-owned implementation details; HostAuth must not bypass or duplicate them |

The active `ITenantContext` must already contain the selected tenant before `AuthenticateAsync` is called. The host retains the selected tenant ID as the requested login context; it must not infer the token tenant from the first membership returned by `AuthenticatedUser.Tenants`.

Only successful Auth results can proceed. Controlled errors such as `Auth.InvalidCredentials` and `Auth.NoTenantAccess` must preserve the existing anti-enumeration behavior at the HTTP boundary. Cancellation and infrastructure exceptions propagate; they are not converted into successful authentication or ordinary permission denial.

Password, password hash and other credential material must never be copied into token claims, response DTOs, logs or audit messages.

## 5. Trusted request context

### 5.1 Tenant context

The shared database package owns the `ITenantContext` abstraction (read-only `TenantId`). HostAuth supplies its scoped implementation and lifecycle:

- During login, it is initialized from the submitted tenant only after catalog existence is rechecked; Auth then validates persisted membership.
- For authenticated requests, it is initialized from the tenant claim only after the JWT has passed signature, issuer, audience, lifetime and claim validation.
- It is request-scoped and immutable for the remainder of that request. A tenant switch requires a new authentication context/token flow.
- Empty, malformed, missing or untrusted tenant values fail closed; they must never fall back to a default tenant.

### 5.2 Actor context

HostAuth supplies a scoped implementation of Auth's `IAuthActorContext` from the validated HUMAN principal:

- `ActorId` equals the validated `sub` / internal `UserId`.
- Actor type is not accepted from a request field or client-controlled claim.
- The persisted Auth actor record remains authoritative.
- Before authentication, no HUMAN actor context is synthesized from the login form.

The same actor-context abstraction can remain uninitialized/unavailable for unauthenticated requests; actor-sensitive Auth operations must fail closed when no trusted actor exists.

## 6. Authorization boundary

HostAuth.Hosting consumes Auth's `IAuthAuthorizationService`:

- `IsHumanContextValidAsync(UserId, TenantId, cancellationToken)` validates the current HUMAN account, actor and membership for the trusted tenant.
- `IsAuthorizedAsync(UserId, TenantId, ModuleCode, PermissionCode, cancellationToken)` evaluates current persisted RBAC state.
- The tenant passed to either operation must match the request-scoped `ITenantContext` inside Auth.
- HostAuth must call persisted authorization for protected operations. JWT role/permission claims are not authoritative and must not be used as a positive authorization cache.
- Revocation, expiry, user/actor deactivation and catalog deactivation must take effect on the next authorization evaluation.
- `false` is an ordinary invalid-context/denial result. Database or required security-infrastructure failures propagate and fail closed; they must not be converted into `false`.

HostAuth.Hosting may centralize endpoint policy-to-permission mapping, but the product remains responsible for declaring which business operation requires which module and permission. Auth remains the authority for whether the persisted assignment grants it.

## 7. Token issuer and signing-key boundary

### 7.1 Approved token issuer port

HostAuth.Hosting requires an issuer capability but Auth does not provide it. Approved internal contract:

```csharp
public interface IHostAuthTokenIssuer
{
    Task<IssuedHostAuthToken> IssueHumanAsync(
        Guid userId,
        Guid tenantId,
        CancellationToken cancellationToken = default);
}

public sealed record IssuedHostAuthToken(
    string AccessToken,
    DateTimeOffset ExpiresAtUtc);
```

The issuer receives only the validated internal user and selected tenant identifiers. It must not accept role/permission claims from the login request. Its output contains the bearer token and expiry metadata; signing internals are not exposed to controllers or callers.

The concrete issuer may live in HostAuth.Hosting or be supplied by the executable/consuming host. That placement remains unresolved until the JWT issuance milestone. Whichever layer implements it, the issuer must implement the already-approved HUMAN JWT contract in `JWT_HUMAN_INTEGRATION.md`; this issue does not alter that contract.

### 7.2 Signing-key capability

Signing-key material belongs to the host's protected configuration/secret infrastructure, not Auth and not the tenant catalog. HostAuth.Hosting must not read secrets from source-controlled `appsettings*.json`, request payloads or tenant descriptors.

The eventual issuer must obtain signing material through a host-configured capability/provider. The exact interface and key representation are deliberately deferred until the JWT implementation chooses the supported signing library and key-rotation model. Raw private key material must not be exposed in logs, diagnostics, public options snapshots or API responses.

### 7.3 Configuration ownership

The host supplies and validates the token policy at startup. The policy must cover at least:

- Trusted issuer.
- Required audience.
- Explicitly allowed signing algorithm(s).
- Signing-key source / key identifier.
- Token lifetime and clock-skew policy.
- Required HUMAN claim profile (`sub`, `tenant_id`, `iss`, `aud`, `exp`, `iat`, `jti`).

The issuer and validator must use compatible policy. Invalid or incomplete security configuration prevents startup or token issuance; there is no insecure default, development fallback in production, or unsigned-token mode. Exact option class names, section names and secret-provider integration remain deferred.

## 8. Async, cancellation and dependency failure contract

- Every asynchronous HostAuth port accepts `CancellationToken` and passes it through to catalog, Auth, persistence and signing operations.
- `OperationCanceledException` caused by the supplied token propagates; cancellation is not mapped to invalid credentials or authorization denial.
- Catalog, Auth database, key-provider or signing dependency unavailability prevents authentication/token issuance and protected execution.
- Ordinary invalid credentials, missing tenant membership, invalid HUMAN context and missing permission remain distinguishable controlled outcomes.
- Unexpected internal exceptions retain their classification. HostAuth must not flatten all failures into HTTP 500 or 403.
- No fail-open fallback, default tenant, cached positive permission, alternate identity or automatic tenant substitution is permitted.

HTTP status mapping follows the existing JWT HUMAN integration contract: authentication failures generally map to 401; authenticated but invalid context/insufficient permission to 403; required dependency unavailability to 503; unexpected internal failures to 500. These are host mappings, not new Auth results.

## 9. Dependency-injection lifetime proposal

| Service / context | Proposed lifetime | Reason |
|---|---|---|
| `ITenantContext` implementation | Scoped | Tenant is request-specific and must be stable for the request |
| `IAuthActorContext` implementation | Scoped | Actor comes from the current validated principal |
| Auth `AuthDbContext` | Scoped | EF Core unit-of-work/request scope |
| Auth authorization and administration services | Scoped | Depend on scoped persistence/context services |
| Auth local authentication service and user store | Scoped (or transient only if dependency graph remains scoped-safe) | Use scoped Auth persistence |
| `IHostAuthTenantCatalog` adapter | Scoped by default | May depend on a scoped product catalog/database context |
| `IHostAuthTokenIssuer` | Determined by implementation; never singleton if it captures scoped services | Must safely consume configuration/key-provider dependencies |
| Signing-key provider | Determined by secret-provider client; key material must be protected and rotation-aware | Secret infrastructure ownership remains with host |

The composition root must reject captive scoped dependencies and duplicate registrations that could cause different tenant/actor contexts to be observed by Auth and HostAuth.Hosting within one request.

## 10. Explicit unresolved decisions

The following are intentionally not invented or silently fixed by Issue #83:

1. **Tenant catalog adapter:** exact product repository/service, database, schema and deployment boundary that implements `IHostAuthTenantCatalog`.
2. **Catalog visibility lifecycle (G-01): RESOLVED.** Only active/selectable tenants from the current product deployment are listed. Inactive/suspended, soft-deleted/hard-deleted, internal/administrative-only and cross-product tenants are excluded. Active/selectable tenants are not filtered by Auth memberships or user count.
3. **Public tenant listing policy:** the route and public descriptor are specified in `HOSTAUTH_HTTP_CONTRACTS.md`: `GET /api/v1/auth/tenants`, `TenantId` + `DisplayName`, pre-authentication. Caching, pagination (if needed), rate limits and abuse monitoring remain for their respective implementation/security issues.
4. **Tenant descriptor metadata: RESOLVED for the initial contract.** `TenantId` and `DisplayName` are the only public fields. No additional code, tenant database schema or persistence model is assumed.
5. **Token issuer placement:** concrete issuer implementation in HostAuth.Hosting versus a host-supplied adapter in the executable/product composition root.
6. **Signing technology and rotation:** exact key type, algorithm allow-list, key identifier, rotation overlap and optional public-key/JWKS publication model.
7. **Configuration schema:** options class/section names, environment variable names, secret-store integration and per-environment validation policy.
8. **Token lifetime values:** exact lifetime and clock-skew values remain governed by the approved JWT implementation work; this document does not set new values.
9. **Login throttling:** concrete rate-limit dimensions, thresholds, distributed coordination and failure policy must be decided in the security/operations work. The existing requirement to fail closed when required security coordination is unavailable remains applicable.
10. **Endpoint/policy map:** concrete login/catalog routes and product-specific permission requirements belong to the relevant HTTP and product integration issues, not this internal contract record.

## 11. Approval and contract-test boundary

The contract map in this document has been reviewed and approved. The following declarative ports are now part of `KUKULCAN.SharedKernel.HostAuth.Hosting.Contracts`:

- `IHostAuthTenantCatalog` and `HostAuthTenantDescriptor`.
- `IHostAuthTokenIssuer` and `IssuedHostAuthToken`.

The `KUKULCAN.SharedKernel.HostAuth.Hosting.Tests` suite contains API-shape contract tests that verify:

1. Tenant catalog listing and lookup signatures, cancellation support and the minimal tenant descriptor.
2. Token issuer signature, cancellation support and the restricted HUMAN user/selected-tenant input contract.
3. Token result shape and UTC expiration metadata.
4. Compatibility with Auth's existing `LocalAuthenticationService`, `IAuthActorContext` and `IAuthAuthorizationService` contracts.

These tests deliberately do not claim to verify runtime orchestration, concrete tenant/actor context implementations, dependency-injection scopes, cancellation forwarding by adapters, or actual token issuance. Those behavioral tests belong with the subsequent issues that introduce those implementations. Database-provider persistence tests remain in the Auth suites; HTTP/JWT validation tests remain in the host integration suites.

No Auth public contract, endpoint, middleware, runtime authentication/authorization flow, database object, migration, package version or release is changed by this issue.
