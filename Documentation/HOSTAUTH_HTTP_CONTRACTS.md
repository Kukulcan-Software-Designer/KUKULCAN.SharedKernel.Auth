# HostAuth HTTP Contracts

**Status:** Technical design draft — pending review and approval
**Target component:** `KUKULCAN.SharedKernel.HostAuth` and `KUKULCAN.SharedKernel.HostAuth.Hosting`
**Related component:** `KUKULCAN.SharedKernel.Auth`
**Scope:** Initial HUMAN authentication and HTTP authorization profile

## 1. Purpose

This document defines the proposed public HTTP contract and the boundary between the two HostAuth projects. It establishes which authentication operations are exposed, how local identities are resolved, how a HUMAN access token is issued, and how consuming ASP.NET Core applications validate that token and enforce current tenant and RBAC state.

This is a design document. The routes and wire formats below are proposals for approval; they do not imply that endpoints, middleware, token issuance, or authorization handlers have been implemented.

The contract must consume the existing public Auth APIs without changing their signatures or weakening their security invariants.

## 2. Component responsibilities and request paths

The approved hybrid architecture has two independently built projects:

| Project | Responsibility |
|------------------------------------------|--------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| `KUKULCAN.SharedKernel.HostAuth` | Executable ASP.NET Core application. Exposes the authentication HTTP endpoints and issues product-scoped HUMAN access tokens. |
| `KUKULCAN.SharedKernel.HostAuth.Hosting` | Reusable ASP.NET Core integration library. Supplies bearer validation, trusted request context, persisted HUMAN validation, and RBAC authorization integration to product API hosts. |
| `KUKULCAN.SharedKernel.Auth` | Owns persisted identity, local authentication, tenant membership, HUMAN context validation, current RBAC decisions, and security audit contracts. |

The dependency direction remains:

```text
Product API host
    |
    +--> HostAuth.Hosting
              |
              +--> Auth
HostAuth executable
    |
    +--> HostAuth.Hosting
              |
              +--> Auth
```

Auth must not depend on either HostAuth project.

There are two distinct HTTP paths:

1. **Token acquisition:** the client sends credentials to the HostAuth executable. HostAuth resolves the internal HUMAN identity, validates the selected tenant context, and returns a signed access token.
2. **Protected product requests:** the client sends that token to a product API. The product API uses HostAuth.Hosting locally to validate the JWT and resolve the current persisted HUMAN context and RBAC permission. A product API request must not need to call the HostAuth token endpoint for every authorization decision.

The initial deployment model remains one HostAuth deployment and security configuration per product. A shared multi-product authentication service is outside this design.

## 3. Design principles

1. Auth remains the source of truth for internal identity, tenant membership, and current permissions.
2. HostAuth owns HTTP transport, JWT issuance/validation integration, request context construction, rate limiting, and HTTP error mapping.
3. A HUMAN token represents an internal Auth `UserId`; it does not represent an email address or another client-supplied identifier.
4. A token is not proof that the persisted user, actor, membership, or permission remains active. Those conditions are revalidated against Auth.
5. The tenant context must be resolved from a trusted source before invoking tenant-scoped Auth operations.
6. No client-supplied actor identifier or actor-type value is authoritative.
7. No role or permission claim grants access.
8. Authentication and authorization fail closed when required security infrastructure is unavailable.
9. Public authentication failures must not disclose whether an account or account exists.
10. No refresh-token or advanced session-management behavior is introduced in this phase.

## 4. Proposed HTTP surface

### 4.1 Authentication operations

| Method | Route | Authentication | Purpose |
|--------|----------------------------|-------------------------|------------------------------------------------------------------------------------------------------------|
| GET | `/api/v1/auth/tenants` | Anonymous; rate-limited | Return the selectable tenant catalog for the local sign-in screen. |
| POST | `/api/v1/auth/token/local` | Anonymous; rate-limited | Authenticate a local account in the tenant explicitly selected by the user and issue a HUMAN access token. |

These are the only authentication/token-issuance operations proposed for the initial scope.

The following operations are deliberately not included:

- Refresh-token issuance or rotation.
- Session listing, session revocation, or device management.
- A public token-introspection endpoint.
- SERVICE or SYSTEM token issuance.
- Account registration.
- Password reset/change workflows.
- User, role, permission, catalog, or assignment administration endpoints.
- A logout endpoint that would imply server-side invalidation of otherwise stateless access tokens.

Those capabilities require separate contracts and approval. In particular, account lifecycle operations already have Auth service contracts, but exposing them over HTTP is not part of this first HostAuth surface.

### 4.2 Protected product operations

HostAuth.Hosting does not define product business routes. It provides reusable authentication and authorization integration for routes owned by ATLAS, Ixchel, or another consuming product.

A protected product endpoint declares the required module and permission through trusted server-side endpoint configuration or authorization metadata. The required permission must never be selected by request-body values, query parameters, or client-controlled claims.

The exact public extension-method names and endpoint metadata types are an implementation-level API decision for the later Hosting design; this document fixes their required behavior, not their final C# spelling.

## 5. Local authentication contract

### 5.1 Request

**Route:** `POST /api/v1/auth/token/local`

Content type: `application/json`

```json
{
  "email": "user@example.invalid",
  "password": "<redacted>",
  "tenantId": "00000000-0000-0000-0000-000000000000"
}
```

Contract:

- `email` is required and is passed to the existing Auth local-authentication contract.
- `password` is required and must be treated as secret input.
- The request must include the selected `tenantId`. It must not contain `userId`, `actorId`, `actorType`, roles, or permissions. The selected tenant is an untrusted selection hint, not proof of membership or authorization.
- The HostAuth layer must not canonicalize credentials differently from Auth. Auth owns email canonicalization and password verification.
- Request size and field lengths must be bounded by configuration.

The endpoint maps the request to `LocalAuthenticationRequest(Email, Password)` and invokes `LocalAuthenticationService.AuthenticateAsync`.

### 5.2 Processing

1. Validate that the selected `tenantId` is a syntactically valid GUID and exists in the selectable tenant catalog for this product deployment.
2. Establish the request-scoped `ITenantContext` using the selected tenant before invoking Auth. The client selection chooses the context to test; it does not grant access.
3. Apply distributed authentication rate limiting.
4. Validate the request shape without logging the password.
5. Call `LocalAuthenticationService.AuthenticateAsync`. Auth must reject the attempt if the user does not belong to the selected tenant or cannot authenticate within it.
6. On controlled authentication failure, return the approved generic public error response.
7. On success, obtain the internal `UserId` and the complete membership collection from `AuthenticatedUser`.
8. Validate the HUMAN context for the resolved tenant using `IAuthAuthorizationService.IsHumanContextValidAsync(UserId, TenantId)`.
9. Establish the trusted HUMAN actor context with `ActorId = UserId` for any Auth operation that requires `IAuthActorContext`.
10. Issue the signed HUMAN access token only after all required checks succeed.

The existing Auth authentication service already enforces membership in its active `ITenantContext`. The additional context validation is an explicit issuance-boundary defense and ensures the token is not issued for a stale or invalid HUMAN context.

### 5.3 Success response

**Status:** `200 OK`

```json
{
  "access_token": "<signed-jwt>",
  "token_type": "Bearer",
  "expires_in": 900
}
```

The example value for `expires_in` is illustrative only; the actual lifetime must come from approved configuration. No refresh token is returned.

The response must include no password hash, provider credential, internal persistence identifier, actor identifier, role catalog, or permission list.

## 7. Tenant resolution and tenant selection

### 7.1 Local authentication: explicit tenant selection

The local sign-in screen presents three controls: username/email, password, and a tenant selector. The selector is populated from the HostAuth tenant catalog before credentials are submitted. The user must choose one tenant; the local token request carries that selected tenant identifier.

The catalog operation defined for this contract is `GET /api/v1/auth/tenants`. It returns only the minimum public fields needed to identify a selectable tenant: `TenantId` (GUID) and `DisplayName`. It must not expose database metadata, connection information, secrets, memberships, user information, roles, permissions, internal identifiers, or other tenant metadata. The selector is not a user-specific membership list: the authentication attempt is the point at which Auth verifies whether the supplied credentials are valid for the selected tenant.

**Approved G-01 / HTTP-02 visibility policy:** the anonymous catalog includes every tenant that is active and selectable in the authoritative catalog belonging to the current product deployment. It excludes inactive or suspended tenants, soft-deleted or hard-deleted tenants, internal/administrative-only tenants, and tenants belonging to any other product or deployment. An active/selectable tenant remains listed even when it currently has no Auth users or memberships; filtering by the unauthenticated caller's memberships is prohibited. The product-owned catalog adapter is responsible for applying these lifecycle and deployment-boundary rules before returning descriptors. This policy does not create a tenant table or lifecycle model in Auth.

This policy intentionally reveals only a stable tenant identifier and public display name to anonymous clients so the local sign-in UI can offer an explicit tenant choice. Selection is not authentication, membership proof, or authorization. Auth independently validates credentials and persisted membership for the exact selected tenant. The category-by-category acceptance-test mapping is recorded in `HOSTAUTH_TENANT_CATALOG_VISIBILITY.md` and `HOSTAUTH_TEST_MATRIX.md`.

### 7.2 Mandatory invariant

Auth's local authentication service operate under the active `ITenantContext`. HostAuth must therefore establish the tenant context before calling that service.

For local authentication, the selected `tenantId` is supplied by the user as an explicit context choice. HostAuth may use that value to establish the request-scoped `ITenantContext` only after validating its format and confirming that it belongs to the product's selectable tenant catalog. This does not authenticate the user or prove membership. Auth must independently verify the credentials and persisted membership for that exact tenant. A non-member must be denied, and HostAuth must never fall back to another tenant.

For local users, selecting a different tenant requires a new local authentication request with that tenant selected; it is not a mutation of the current token. Auth must confirm membership and HUMAN context validity before a new token is issued.

A token issued for tenant A must never be used to access tenant B. The old token remains scoped to tenant A until it expires; its persisted context and permissions continue to be evaluated against tenant A.

## 8. HUMAN JWT issuance contract

### 8.1 Claims

The token issuer must implement the approved HUMAN claim contract:

| Claim | Cardinality | Value |
|-------------|---------------------------------|-------------------------------------------------------------------|
| `sub` | Exactly one | Internal Auth `UserId`, canonical lowercase GUID in D format. |
| `tenant_id` | Exactly one | Resolved active `TenantId`, canonical lowercase GUID in D format. |
| `iss` | Exactly one | Configured trusted issuer. |
| `aud` | One JSON claim; string or array | Configured product audience must be present. |
| `exp` | Exactly one | Expiration NumericDate. |
| `iat` | Exactly one | Issued-at NumericDate. |
| `jti` | Exactly one | Unique token identifier. |

The host must reject duplicate, missing, malformed, or non-canonical `sub` and `tenant_id` values during token validation.

### 8.2 Claims that must not be authoritative

The token must not carry or rely on:

- A client-selected `actor_type` claim.
- A client-selected `actor_id` claim.
- Role or permission claims used to grant access.
- Passwords, password hashes, or other authentication secrets.

For the HUMAN profile, the trusted actor is derived by the host from the validated `sub`; its `ActorId` is exactly the same internal `UserId`. Auth persisted state remains authoritative for actor type.

### 8.3 Signing and validation requirements

The issuer and consumers must agree on:

- A configured issuer and product-specific audience.
- An explicit allowlist of signing algorithms; algorithm negotiation from an untrusted token is forbidden.
- Protected signing-key storage and key rotation.
- Key identification and rollover behavior so consumers can validate tokens during an approved rotation window.
- Maximum token lifetime and permitted clock skew.
- Required validation of signature, issuer, audience, expiration, and issued-at policy.
- Unique `jti` generation.

The exact algorithm, key type, rotation procedure, lifetime, and clock-skew values are configuration/security decisions that remain open for approval. They must not be inferred from the illustrative `expires_in` value above.

The initial deployment must use product-specific issuer/audience/signing configuration. Signing keys must not be shared across independent product deployments unless a future architecture explicitly approves that trust relationship.

## 9. Protected request validation and authorization

HostAuth.Hosting must integrate into the consuming ASP.NET Core request pipeline in this logical order:

1. Extract the bearer token from the standard `Authorization: Bearer` header.
2. Validate signature, explicitly allowed algorithm, issuer, audience, lifetime, and required standard claims.
3. Require exactly one canonical `sub` and `tenant_id`; parse both as GUIDs.
4. Establish a trusted request-scoped `ITenantContext` from the validated `tenant_id`.
5. Derive the HUMAN actor context from `sub`; set `IAuthActorContext.ActorId = UserId`. Never read actor identity or actor type from request data.
6. Call `IAuthAuthorizationService.IsHumanContextValidAsync(UserId, TenantId)`.
7. If the endpoint requires a permission, call `IsAuthorizedAsync(UserId, TenantId, ModuleCode, PermissionCode)` using the permission configured by the product endpoint.
8. Execute the product endpoint only after all required checks succeed.

The HUMAN context check and RBAC check are separate:

- A valid HUMAN context does not imply any business permission.
- RBAC evaluation does not replace the HUMAN-specific context check.
- A valid JWT does not override account deactivation, logical deletion, actor deactivation, tenant-membership removal, role revocation, role deactivation, permission deactivation, or assignment expiry.

The existing Auth contract does not authorize from token role/permission claims. There is no positive authorization cache in the approved design. A revocation or expiry must affect the next authorization evaluation even while the JWT itself remains within its lifetime.

### 9.1 Pipeline placement

The consuming product host must ensure that authentication and trusted tenant/actor context establishment occur before any component that performs tenant-scoped database access.

The precise middleware/endpoint-filter/authorization-handler composition is part of the later HostAuth.Hosting technical architecture. Regardless of the selected ASP.NET Core mechanism, it must preserve the order and invariants above.

## 10. HTTP response and error contract

### 10.1 Successful responses

| Operation | Status |
|----------------------|----------|
| Local token issuance | `200 OK` |

### 10.2 Failure mapping

| Condition | HTTP status | Public behavior |
|----------------------------------------------------------------------------------------------------|------------:|----------------------------------------------------------------------------------|
| Missing bearer token, invalid signature, issuer, audience, lifetime, or unsupported algorithm | 401 | Generic authentication challenge. |
| Missing, duplicate, malformed, or non-canonical required identity claims | 401 | Generic authentication challenge. |
| Invalid local credentials | 401 | Generic authentication failure; no account-existence disclosure. |
| Authenticated identity has no access to the resolved tenant, or persisted HUMAN context is invalid | 403 | Generic access-denied response. |
| Valid HUMAN context but insufficient RBAC permission | 403 | Generic access-denied response. |
| Auth database or required security infrastructure unavailable | 503 | Dependency unavailable; do not report an authorization denial. |
| Distributed rate-limit coordinator unavailable where required by policy | 503 | Fail closed; do not bypass the rate limiter. |
| Malformed request representation or missing required request fields | 400 | Safe validation response without echoing secrets. |
| Unexpected, unclassified internal failure | 500 | Generic server error; preserve internal classification in protected diagnostics. |

The distinction between 503 and 500 is mandatory. Database/security dependency unavailability must not be flattened into 403 or an unclassified 500.

The public response uses the RFC 9457 Problem Details representation with content type `application/problem+json; charset=utf-8`. The standard members are `type` (`about:blank`), `title`, `status`, `detail`, and `instance` (request path without query-string values). The implementation adds stable `code` and `correlationId` extensions. Error responses use `Cache-Control: no-store`.

The initial stable public codes are:

| Public code | Status | Meaning |
|--------------------------|-------:|--------------------------------------------------------------------------------------------------------------|
| `authentication_failed` | 401 | Credentials could not be validated; unknown account and incorrect credentials have the same public response. |
| `access_denied` | 403 | HUMAN context is invalid for the selected tenant or the identity lacks permission. |
| `dependency_unavailable` | 503 | A required Auth/security dependency is unavailable. |
| `invalid_request` | 400 | The request representation cannot be processed. |
| `internal_error` | 500 | An unexpected failure occurred. |

Internal Auth error codes, exception messages/types, provider responses, SQL details, signing-key information, and stack traces must not be returned. Controlled application results must be translated into explicit HostAuth failure classifications; arbitrary exception messages must never determine a public code. `Auth.InvalidCredentials` maps to the generic 401 response, while `Auth.NoTenantAccess` maps to the generic 403 access-denied response. Dependency failures remain 503 and must not be flattened into 401, 403, or 500.

All responses carry a validated `X-Correlation-ID` header. A single inbound value is propagated only if it is 1–128 ASCII characters from `[A-Za-z0-9._-]`; missing, duplicated, oversized, or malformed values are replaced with a safe trace identifier or generated GUID. The same value is exposed in the Problem Details `correlationId` extension, `HttpContext.TraceIdentifier`, and the request logging scope. Logs include operation category, outcome/classification, elapsed time, HTTP method where applicable, and correlation ID. Passwords, provider credentials, bearer tokens, signing keys, query strings, and full sensitive request bodies must not be logged by the middleware. Exception objects are retained only in protected server-side diagnostics.

The reusable implementation and complete mapping table are documented in `HOSTAUTH_HTTP_ERROR_MAPPING.md`.

### 10.3 Authentication failure normalization

At minimum, the public response for `Auth.InvalidCredentials`  must not reveal whether the supplied email  exists.

Internal diagnostics must preserve the original controlled Auth classification. Cancellation must propagate through the request pipeline and must not be converted into a successful response.

## 11. Rate limiting, transport, and browser security

- Both token endpoints require configurable distributed rate limiting.
- Rate-limit policies must support the local authentication dimension and must not rely solely on in-memory counters in a multi-instance deployment.
- If the required distributed coordinator is unavailable, authentication fails closed with a service-unavailable result.
- Rate limiting must avoid creating an account-enumeration oracle through materially different public responses.
- HTTPS is mandatory outside explicitly isolated local development.
- Bearer tokens are returned in the response body and sent by clients in the Authorization header; the initial contract does not use authentication cookies.
- CORS must be restricted to configured product origins. Wildcard origins with credentials are not permitted.
- Because the initial contract uses bearer headers rather than ambient cookies, cookie-based CSRF defenses are not part of this token transport. Any future cookie transport requires a separate security design.
- Request body sizes, timeouts, and provider-validation outbound HTTP behavior must be bounded.
- Security-sensitive configuration and secrets must be injected through protected configuration sources, not committed to the repository.

## 12. Cancellation, observability, and audit

- Every endpoint must propagate the ASP.NET Core request cancellation token into Auth and provider-validation operations.
- Cancellation is not an authentication failure and must not be translated to 401, 403, or 500.
- Logs should include correlation ID, operation category, provider identifier where safe, outcome classification, and elapsed time.
- Logs must not contain credentials, tokens, password hashes, or signing material.
- Existing Auth identity/audit services remain responsible for their documented persisted audit events. Host HTTP access logs are not a replacement for Auth transactional security audit.
- Unexpected exceptions must be logged with protected diagnostic detail and mapped to the approved public error response.

## 13. Configuration contract dependencies

The HTTP contract depends on configuration for:

- Product/deployment identity.
- Trusted issuer and required audience.
- JWT signing key source, algorithm allowlist, key identifier, and rotation.
- Token lifetime and clock skew.
- Trusted tenant-resolution strategy and mapping.
- Auth database/provider configuration and required dependencies.
- Local password-verification configuration.
- Distributed rate-limit coordinator and endpoint policies.
- CORS allowed origins.
- Request size/time limits and outbound provider-validation timeouts.
- Health/readiness behavior and dependency checks.

The exact configuration schema and environment-variable names belong in `HOSTAUTH_CONFIGURATION.md`; they are not defined by this HTTP contract.

## 14. Explicitly out of scope

The initial HUMAN HTTP contract does not implement:

- SERVICE or SYSTEM authentication profiles.
- Refresh tokens, long-lived sessions, session revocation, or token introspection.
- Product business APIs.
- User registration, password reset, or user lifecycle administration.
- RBAC catalog or assignment administration endpoints.
- Shared multi-product token issuance.
- Positive RBAC caching or authorization decisions based solely on JWT claims.

These are not implied by the existence of corresponding Auth domain services.

## 15. Decisions required before implementation

The following decisions must be reviewed and approved before functional implementation begins:

| ID | Decision | Current position |
|---------|-------------------------------------------------------------------------------|------------------------------------------------------------------------------------------------------------------------------------------------------|
| HTTP-01 | Public route names and API version prefix | Proposed routes in section 4; approval required. |
| HTTP-02 | Local tenant catalog exposure | **Approved:** anonymous listing includes active/selectable tenants in the current product deployment only; inactive/suspended, deleted, internal-only and cross-product tenants are excluded. Public projection is `TenantId` + `DisplayName`; no membership filtering. See `HOSTAUTH_TENANT_CATALOG_VISIBILITY.md`. |
| HTTP-04 | JWT signing algorithm and key type | Explicit allowlist required; exact choice pending security approval. |
| HTTP-05 | Signing-key storage, key identifier, rotation, and rollover | Required; exact operational policy pending. |
| HTTP-06 | Access-token lifetime and clock skew | Configuration-driven; concrete values pending. |
| HTTP-07 | Provider credential wire formats and provider-specific audience configuration | Must match existing Auth adapters; publish exact supported formats. |
| HTTP-08 | Distributed rate-limit technology, keys, thresholds, and fail-closed behavior | Fail closed is approved; concrete policies and technology pending. |
| HTTP-09 | Public Problem Details schema and stable public error codes | Implemented for Issue #87 in `HOSTAUTH_HTTP_ERROR_MAPPING.md`; detailed contract remains subject to design-document review. |
| HTTP-10 | Exact Hosting integration API and middleware/handler placement | Required behavior is specified; C# API and pipeline mechanism belong to the Hosting architecture. |

No implementation may resolve an open decision by silently trusting client-supplied tenant/actor data, adding unapproved Auth contracts, weakening the HUMAN JWT contract, or introducing refresh/session behavior.

## 16. Acceptance criteria for this document

This contract is ready for implementation planning only when:

- The two token issuance routes and the tenant catalog route, including their request/response semantics, are approved.
- The local tenant catalog visibility policy is approved as documented in `HOSTAUTH_TENANT_CATALOG_VISIBILITY.md` (G-01 / HTTP-02).
- The HUMAN claim contract and token-signing/key-management policy are approved.
- The local failure mappings and anti-enumeration behavior are approved.
- The protected-request validation order and current RBAC evaluation requirements are approved.
- Rate-limiting and dependency-unavailability behavior are approved.
- The boundary between HostAuth executable endpoints and HostAuth.Hosting consumer integration is accepted.

After approval, the next deliverables are the complete HTTP/Hosting test matrix and the TDD implementation plan. Functional implementation remains blocked until those deliverables and their implementation scope are explicitly approved.
