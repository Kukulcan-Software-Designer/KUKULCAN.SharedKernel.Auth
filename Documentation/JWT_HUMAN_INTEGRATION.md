# JWT HUMAN Integration Contract

## 1. Scope and implementation boundary

The approved JWT contract initially covers HUMAN identities only. Auth remains a .NET class library: it does not issue, sign, serialize, or validate the consuming application's access token and it does not expose HTTP endpoints.

The consuming host is responsible for authenticating the request, validating the JWT, extracting trusted claims, establishing tenant and actor context, and mapping results to HTTP. Auth is responsible for checking the internal user, HUMAN actor, tenant membership and current persisted authorization state.

The planned KUKULCAN.SharedKernel.HostAuth may later provide a reusable ASP.NET Core boundary. It is not currently implemented by this repository.

## 2. HUMAN identity invariants

- JWT sub is the internal Auth UserId.
- The persisted HUMAN actor satisfies ActorId = UserId.
- The token's tenant_id represents the selected active tenant.
- Auth verifies that the tenant_id matches the trusted ITenantContext.
- Auth verifies that the user and actor are active and the account is not logically deleted.
- Auth verifies persisted membership between UserId and TenantId.
- Actor type is resolved from persisted AuthActorEntity state, not from a client-controlled claim.
- The first profile does not authorize SERVICE or SYSTEM identities.

## 3. Claims contract

The approved HUMAN token contains the following identity claims:

| Claim | Cardinality | Contract |
|-----------|-------------|----------------------------------------|
| sub | Exactly one | Canonical GUID for the internal UserId |
| tenant_id | Exactly one | Canonical GUID for the active tenant |

The required standard JWT claims are:

| Claim | Cardinality | Contract |
|-------|---------------------------------|----------------------------------------------------------------------------------------|
| iss | Exactly one | Must match a configured trusted issuer |
| aud | One JSON claim; string or array | Must include the configured audience; additional audiences follow explicit host policy |
| exp | Exactly one | Required expiration NumericDate |
| iat | Exactly one | Required issued-at NumericDate |
| jti | Exactly one | Required unique token identifier |

Identity GUID values use canonical D format in lowercase. Duplicate, missing, malformed, or non-canonical identity claims are rejected by the host before calling Auth.

Role and permission claims are not authoritative. The approved contract does not use embedded role or permission claims to grant access. The host may include only non-sensitive metadata justified by its token policy; credentials, password hashes, provider tokens and unnecessary personal data are excluded.

## 4. Host validation sequence

1. Receive the bearer token from the HTTP request.
2. Validate signature using trusted signing keys and explicitly allowed algorithms.
3. Validate issuer against configured trusted issuers.
4. Validate audience; the configured audience must be present in aud.
5. Validate exp, nbf when present, iat policy and token lifetime/clock skew.
6. Require exactly one sub, tenant_id and jti.
7. Parse sub and tenant_id as canonical lowercase GUID values.
8. Construct a trusted principal and tenant context.
9. Populate IAuthActorContext from the validated HUMAN identity; ActorId is the parsed UserId.
10. Call IAuthAuthorizationService.IsHumanContextValidAsync(UserId, TenantId).
11. If the context is valid, call IsAuthorizedAsync for the required module and permission.
12. Execute the protected product operation only after both context and permission checks succeed.

The host must not infer the actor type from an untrusted claim. It must not accept UserId, TenantId, or ActorId from a request body as a substitute for the validated principal.

## 5. Auth context-validation contract

    Task<bool> IsHumanContextValidAsync(
        Guid userId,
        Guid tenantId,
        CancellationToken cancellationToken = default);

The method validates non-empty identifiers, tenant-context equality, active and non-deleted user state, active persisted HUMAN actor, ActorId = UserId, matching persisted UserId, and persisted membership in the requested tenant.

It returns false for an ordinary invalid context, including a tenant mismatch or missing/inactive identity. Empty identifiers are argument errors. Cancellation and database/infrastructure failures propagate and must not be interpreted as a valid context.

This check is distinct from IsAuthorizedAsync. A valid HUMAN context does not automatically grant any business permission.

## 6. Current authorization and token staleness

IsAuthorizedAsync reads persisted RBAC state for the requested UserId, TenantId, module and permission. It does not treat claims embedded in the token as a permission cache.

As a result:

- A revoked assignment is ineffective on the next authorization evaluation.
- An expired assignment is ineffective when the current UTC instant reaches ExpiresAtUtc.
- A deactivated role, module or permission no longer grants access.
- A tenant switch requires a new trusted tenant context and a fresh membership check.
- Auth/database unavailability is a failure, never an authorization grant.

The host must call the persisted authorization contract on protected operations or implement only a separately approved caching design that preserves the no-positive-cache contract.

## 7. Failure classification and HTTP mapping

HTTP mapping belongs to the host. The host must preserve failure classification rather than converting every internal failure into one status.

| Condition | Auth/host meaning | Typical HTTP mapping |
|-----------------------------------------------------------------------------|-----------------------------------------------------|----------------------|
| Missing/invalid token, signature, issuer, audience, lifetime | Authentication failure | 401 |
| Missing, duplicate, malformed or non-canonical sub/tenant_id | Invalid authenticated identity context | 401 |
| User/actor inactive, deleted, missing membership or insufficient permission | Authenticated identity lacks valid context/access | 403 |
| Auth database or required security infrastructure unavailable | Authentication/authorization dependency unavailable | 503 |
| Unexpected internal failure not classifiable as dependency unavailability | Server failure | 500 |

These mappings are host integration guidance, not HTTP behavior implemented by the Auth library. The host must not report a database outage as an ordinary permission denial if doing so would conceal an availability failure.

## 8. SERVICE and SYSTEM

SERVICE requires a separate token profile, trusted service authentication, persisted SERVICE actor resolution and explicit delegation rules. SYSTEM remains reserved for internal operations. Neither profile is inferred from HUMAN claims or accepted by simply changing a client-controlled actor-type value.

## 9. Required host integration tests

The consuming host must test at least:

- Valid HUMAN JWT, active account, active actor and tenant membership.
- Invalid signature, issuer, audience, expiry and unsupported algorithm.
- Missing, duplicated, malformed and non-canonical sub and tenant_id.
- Tenant context mismatch.
- Inactive user, inactive actor and logically deleted user.
- Missing tenant membership.
- Valid context but insufficient RBAC permission.
- Revoked or expired assignment despite a still-valid JWT.
- Deactivated module, role or permission.
- Auth/database unavailable and correct 503/500 distinction.
- Positive control with a valid HUMAN identity and active permission.
- Cancellation and propagation behavior.

Run provider-level persistence tests in the Auth test suites and HTTP/status tests in the actual consuming host. The Auth repository's console sample is not a substitute for host integration coverage.
