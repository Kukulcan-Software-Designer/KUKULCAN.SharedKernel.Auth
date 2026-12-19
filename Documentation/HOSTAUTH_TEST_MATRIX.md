# HostAuth HTTP and Hosting Test Matrix

**Status:** Review draft — pending approval
**Related contract:** `HOSTAUTH_HTTP_CONTRACTS.md`
**Scope:** Initial HUMAN authentication and consumer-host authorization

## 1. Purpose and test strategy

This matrix translates the proposed HTTP contract into verifiable tests for the HostAuth executable and HostAuth.Hosting. It is a planning artifact only; no functional tests or implementation are created by this document.

Tests must use isolated fixtures and deterministic clocks/keys where practical. Auth persistence integration tests must exercise the supported database providers in the existing repository test strategy. HTTP tests must use ASP.NET Core integration hosting rather than only testing controller/handler methods in isolation.

Test layers:

- **Unit:** validators, claim parsing, tenant selection validation, error mapping, options validation, and small policy components.
- **Integration:** Auth services, database persistence, trusted contexts, JWT validation, and authorization handlers.
- **HTTP integration:** real in-memory ASP.NET Core pipeline, routes, status codes, serialization, middleware order, and dependency failures.
- **Security/negative:** spoofing, replay, malformed tokens, enumeration, tenant isolation, rate-limit bypass, and secret leakage.
- **Operational:** readiness, signing-key rotation, dependency failure, cancellation, and multi-instance rate limiting.

## 2. Test identifiers and traceability

| Requirement | Coverage area |
|-------------|---------------------------------------------------------------|
| HTTP-01 | Route/method/version and request/response contract |
| HTTP-02 | Local tenant catalog visibility and safe projection |
| HTTP-03 | Local selected-tenant resolution |
| HTTP-04–06 | JWT signing, validation, key rotation, lifetime, clock skew |
| HTTP-07 | Provider credential adapter contract |
| HTTP-08 | Distributed rate limiting and fail-closed behavior |
| HTTP-09 | Problem Details and public error normalization |
| HTTP-10 | Hosting registration and ASP.NET Core pipeline integration |
| HUMAN-CTX | Persisted HUMAN context validation |
| RBAC | Current permission evaluation and immediate revocation/expiry |
| AUDIT | Secret-safe logs and existing Auth audit boundaries |

## 3. HostAuth executable — tenant catalog

| ID | Scenario | Expected result | Type |
|---------|----------------------------------------------------------------------|-----------------------------------------------------------------------------------|-------------|
| CAT-001 | Request tenant catalog | 200 and only approved public tenant fields (`TenantId`, `DisplayName`) | HTTP |
| CAT-002 | Active/selectable tenant in the current product deployment | Included exactly once | Integration |
| CAT-003 | Inactive or suspended tenant | Excluded | Security |
| CAT-004 | Soft-deleted or hard-deleted tenant | Excluded | Security |
| CAT-005 | Internal/administrative-only tenant | Excluded | Security |
| CAT-006 | Tenant belonging to another product/deployment | Excluded; no cross-product disclosure | Security |
| CAT-007 | Active/selectable tenant has no Auth users or memberships | Included; catalog is not membership-filtered | Security |
| CAT-008 | Catalog projection/serialization | Only `TenantId` and `DisplayName`; no connection strings, DB metadata, secrets, memberships, users, roles, permissions or internal identifiers | Security |
| CAT-009 | Catalog dependency unavailable | 503; no empty-success response | HTTP |
| CAT-010 | Catalog rate limit exceeded | Configured throttling response; no bypass | HTTP |
| CAT-011 | Tenant display names contain markup/control characters | Safely encoded as text; no executable content | Security |

### 3.1 G-01 / HTTP-02 policy-to-test traceability

| Policy category | Approved decision | Acceptance test |
|---|---|---|
| Active and selectable, current deployment | Include | CAT-002 |
| Inactive | Exclude | CAT-003 |
| Suspended | Exclude | CAT-003 |
| Soft-deleted | Exclude | CAT-004 |
| Hard-deleted | Exclude | CAT-004 |
| Internal/administrative-only | Exclude | CAT-005 |
| Other product/deployment | Exclude | CAT-006 |
| Active/selectable but no Auth users or memberships | Include; never filter by caller membership | CAT-007 |
| Public projection | `TenantId` and `DisplayName` only | CAT-001, CAT-008 |

These are acceptance scenarios for the catalog implementation in Issue #89. Issue #88 records the approved policy and traceability; it does not introduce a runtime endpoint, adapter, or behavior test ahead of that implementation.

## 4. HostAuth executable — local authentication

| ID | Scenario | Expected result | Type |
|---------|-------------------------------------------------------------------|-------------------------------------------------------------------|----------------------|
| LOC-001 | Valid credentials and selected tenant membership | 200; HUMAN access token issued | HTTP integration |
| LOC-002 | Valid credentials but user is not a member of selected tenant | 403; no token | HTTP integration |
| LOC-003 | Invalid password | Generic 401; no token | HTTP integration |
| LOC-004 | Unknown email | Same public response shape/status as invalid password | Security |
| LOC-005 | Empty/malformed email or missing password | 400; no secret echo | HTTP |
| LOC-006 | Missing tenant identifier | 400; no Auth invocation | HTTP |
| LOC-007 | Malformed/empty tenant GUID | 400; no Auth invocation | Unit/HTTP |
| LOC-008 | Tenant does not exist in selectable catalog | 400 or approved non-enumerating selection error; no token | HTTP |
| LOC-009 | Tenant exists but is inactive/not selectable | Rejected; no token | HTTP |
| LOC-010 | Client submits another user's UserId/ActorId/ActorType | Fields rejected/ignored; cannot affect identity | Security |
| LOC-011 | Client submits roles/permissions | Cannot influence token or authorization | Security |
| LOC-012 | User deactivated after prior successful login | New login rejected | Integration |
| LOC-013 | User logically deleted | New login rejected | Integration |
| LOC-014 | Actor deactivated | New login rejected | Integration |
| LOC-015 | Actor is not HUMAN or ActorId != UserId | No HUMAN token | Integration |
| LOC-016 | Membership revoked before login | No token | Integration |
| LOC-017 | Membership removed between authentication and issuance validation | Issuance fails; no token | Integration |
| LOC-018 | User belongs to multiple tenants; selects tenant A | Token tenant claim is A only | Integration |
| LOC-019 | Same user selects tenant B | Token tenant claim is B only after membership check | Integration |
| LOC-020 | User selects a tenant to which they do not belong | No token; never silently fall back to another tenant | Security |
| LOC-021 | Password appears in logs/Problem Details/trace | Test fails; no secret disclosure | Security |
| LOC-022 | Cancellation during Auth call | Cancellation propagates; no token | Integration |
| LOC-023 | Auth DB unavailable | 503, not 403/401/500 | HTTP integration |
| LOC-024 | Unexpected internal exception | 500 generic response; protected diagnostic retains classification | HTTP integration |
| LOC-025 | Concurrent repeated invalid attempts | Distributed policy applied consistently | Security/operational |

## 6. JWT issuance and validation

| ID | Scenario | Expected result | Type |
|---------|-----------------------------------------------------------|-------------------------------------------------------------------------|------------------|
| JWT-001 | Issue HUMAN token | `sub=UserId`, `tenant_id=TenantId`, configured `iss/aud`, `iat/exp/jti` | Unit/integration |
| JWT-002 | Token contains duplicate sub or tenant_id | Issuer never emits; validator rejects | Security |
| JWT-003 | Token contains malformed/non-canonical GUID claims | 401 | Security |
| JWT-004 | Token has no sub or tenant_id | 401 | HTTP |
| JWT-005 | Token has invalid signature | 401 | HTTP |
| JWT-006 | Token uses algorithm outside allowlist or `none` | 401 | Security |
| JWT-007 | Token has wrong issuer | 401 | HTTP |
| JWT-008 | Token audience is a string matching configured audience | Accepted if all other checks pass | Unit |
| JWT-009 | Token audience is an array containing configured audience | Accepted if all other checks pass | Unit |
| JWT-010 | Token audience does not contain configured audience | 401 | HTTP |
| JWT-011 | Token expired | 401 | HTTP |
| JWT-012 | Token not yet valid / issued-at violates policy | 401 | Unit/HTTP |
| JWT-013 | Clock skew at configured boundary | Exact configured behavior | Unit |
| JWT-014 | Token lifetime exceeds configured maximum | Issuance rejected/options invalid | Unit |
| JWT-015 | Token has client-supplied actor_type/actor_id | Claims ignored or rejected; actor derived from sub | Security |
| JWT-016 | Token contains role/permission claims | Claims do not grant authorization | Security |
| JWT-017 | Token from another product issuer/audience/key | 401 | Security |
| JWT-018 | Missing signing key/configuration | Startup/readiness failure; no insecure fallback | Operational |
| JWT-019 | Key rotation with current key | Accepted | Integration |
| JWT-020 | Old key during configured rollover window | Accepted only within approved overlap | Integration |
| JWT-021 | Old key after rollover window | 401 | Integration |
| JWT-022 | Unknown key identifier | 401; no untrusted dynamic key retrieval | Security |
| JWT-023 | Unique jti generation under concurrency | No duplicates in test sample | Unit |
| JWT-024 | Token/secret appears in logs or exception payload | Test fails | Security |

## 7. HostAuth.Hosting — request context and pipeline

| ID | Scenario | Expected result | Type |
|---------|------------------------------------------------------------|-----------------------------------------------------------------|------------------|
| HST-001 | Hosting services registered with valid configuration | DI resolves required services | Integration |
| HST-002 | Missing/invalid mandatory options | Startup validation fails clearly | Unit/integration |
| HST-003 | Valid bearer token | Claims principal established | HTTP integration |
| HST-004 | Missing bearer token | 401 challenge | HTTP |
| HST-005 | Invalid bearer token | 401 | HTTP |
| HST-006 | Valid token sets scoped ITenantContext from tenant_id | Correct tenant visible to downstream Auth services | Integration |
| HST-007 | Valid HUMAN token sets IAuthActorContext.ActorId from sub | ActorId equals UserId | Integration |
| HST-008 | Header/body/query attempts to override tenant context | Ignored/rejected; validated token context remains authoritative | Security |
| HST-009 | Header/body/query attempts to override actor context | Ignored/rejected | Security |
| HST-010 | Context established after a tenant-scoped service executes | Test fails; pipeline order must prevent it | Integration |
| HST-011 | Scoped contexts isolated across concurrent requests | No tenant/actor leakage | Security |
| HST-012 | Anonymous endpoint explicitly allowed | No bearer required | HTTP |
| HST-013 | Protected endpoint without required permission metadata | Fail-safe policy; no accidental allow | Integration |
| HST-014 | Endpoint permission metadata configured | Correct module/permission evaluated | Integration |
| HST-015 | Client query/body chooses permission code | Cannot alter server-defined requirement | Security |
| HST-016 | Cancellation during context validation | Propagates | Integration |

## 8. Persisted HUMAN context and RBAC enforcement

| ID | Scenario | Expected result | Type |
|-----------|-----------------------------------------------------|-------------------------------------------------------------|------------------|
| AUTHZ-001 | Active HUMAN user, actor, and membership | Context valid | Integration |
| AUTHZ-002 | User inactive | 403; endpoint not executed | Integration |
| AUTHZ-003 | User logically deleted | 403 | Integration |
| AUTHZ-004 | Actor inactive | 403 | Integration |
| AUTHZ-005 | Actor type not HUMAN | 403 | Integration |
| AUTHZ-006 | ActorId != UserId | 403 | Integration |
| AUTHZ-007 | Tenant membership absent/revoked | 403 | Integration |
| AUTHZ-008 | Tenant in token differs from route/business tenant | 403; no cross-tenant access | Security |
| AUTHZ-009 | HUMAN context valid but no required role/permission | 403 | Integration |
| AUTHZ-010 | Permission granted and active | Endpoint executes | Integration |
| AUTHZ-011 | Role assignment revoked after token issuance | Next request denied | Integration |
| AUTHZ-012 | Assignment expires while token remains valid | Next request denied | Integration |
| AUTHZ-013 | Role/module/permission deactivated | Next request denied | Integration |
| AUTHZ-014 | Permission union from multiple active roles | Allowed only when at least one current assignment grants it | Integration |
| AUTHZ-015 | RBAC database unavailable | 503; no fail-open | HTTP integration |
| AUTHZ-016 | HUMAN context check unavailable | 503; no fail-open | HTTP integration |
| AUTHZ-017 | RBAC check invoked without HUMAN context check | Test fails; sequence is mandatory | Integration |
| AUTHZ-018 | Positive authorization cache accidentally enabled | Test detects stale grant after revocation | Security |

## 9. HTTP errors, anti-enumeration, and security headers

| ID | Scenario | Expected result | Type |
|---------|---------------------------------------------------|--------------------------------------------------------------|---------------|
| ERR-001 | Invalid local credentials vs unknown email | Same status, public code, and response shape | Security |
| ERR-002 | Unknown account vs invalid local credential | Same public authentication response where required by policy | Security |
| ERR-003 | Missing/invalid bearer token | 401 Problem Details/challenge; no internal details | HTTP |
| ERR-004 | Invalid HUMAN context | 403; no sensitive reason disclosure | HTTP |
| ERR-005 | Insufficient RBAC | 403; no permission catalog disclosure | HTTP |
| ERR-006 | Auth dependency unavailable | 503 | HTTP |
| ERR-007 | Rate-limit coordinator unavailable | 503 | HTTP |
| ERR-008 | Unexpected exception | 500 generic; trace ID present | HTTP |
| ERR-009 | Malformed request | 400; no submitted secret echoed | HTTP |
| ERR-010 | Response headers | HTTPS deployment and approved security headers | HTTP/security |
| ERR-011 | CORS disallowed origin | No permissive CORS response | Security |
| ERR-012 | Wildcard origin combined with credentials | Configuration rejected | Security |
| ERR-013 | Correlation ID propagation | Present and consistent | Integration |
| ERR-014 | Exception/SQL/provider details in public response | None | Security |

## 10. Distributed rate limiting and operational behavior

| ID | Scenario | Expected result | Type |
|----------|--------------------------------------------------|------------------------------------------------------------------|-------------|
| RATE-001 | Local login under configured limit | Request proceeds | Integration |
| RATE-002 | Local login over configured limit | Throttled according to approved policy | Integration |
| RATE-003 | Local login over configured limit | Throttled according to local authentication policy | Integration |
| RATE-004 | Multiple HostAuth instances share coordinator | Aggregate limit enforced across instances | Operational |
| RATE-005 | Process restart | Limits are not reset if coordinator policy requires shared state | Operational |
| RATE-006 | Coordinator unavailable | Authentication fails closed | Operational |
| RATE-007 | Spoofed forwarded IP/header | Cannot bypass policy; trusted proxy list enforced | Security |
| RATE-008 | Rate-limit key leaks raw email/password/token | Test fails; identifiers are protected/hashed as designed | Security |
| OPS-001 | Readiness with all required dependencies healthy | Ready | Operational |
| OPS-002 | Required Auth DB unavailable | Not ready / dependency status surfaced safely | Operational |
| OPS-003 | Signing material unavailable | Not ready; no fallback key | Operational |
| OPS-004 | Password verification dependency unavailable | Local readiness/operation reflects dependency policy | Operational |
| OPS-005 | Graceful shutdown/cancellation | In-flight operations cancel safely | Operational |

## 11. Cross-provider Auth integration

Where a test depends on persisted Auth state, repeat the relevant integration scenarios against the repository's supported provider matrix:

- PostgreSQL 16.15.
- SQL Server 2022 CU14.
- MySQL 8.4.13.

At minimum, execute context validity, membership isolation, deactivation/deletion, RBAC grant/revocation, assignment expiry, and DB-unavailable behavior on all three providers. Provider-specific setup must not alter the externally visible HTTP contract.

## 12. Coverage and quality gates

Coverage targets for new HostAuth code are proposed as follows, pending repository policy confirmation:

- 100% line and branch coverage for security-critical claim parsing, tenant-selection validation, actor-context derivation, and HTTP error mapping.
- 100% branch coverage for token validation policy decisions and fail-closed paths.
- At least 95% line coverage and 90% branch coverage for the remaining new production code.
- No unexplained uncovered security-critical branches.
- All HTTP contract scenarios pass in integration tests.
- No flaky time-dependent tests; use injected clock/time abstractions.
- No test may rely on production signing secrets or real customer credentials/accounts.
- Full existing Auth regression suites remain green; no existing contract may be weakened.

Coverage is necessary but does not replace the security and negative tests in this matrix.

## 13. Implementation blockers and approval gates

Before the corresponding test suites can be finalized, approve:

1. Local tenant catalog visibility (G-01 / HTTP-02) is approved; implementation must satisfy the active/selectable current-product policy and CAT-001 through CAT-011.
2. Local selected-tenant context is established before Auth and membership is verified by Auth.
3. JWT algorithm, key type/storage, rotation overlap, lifetime, and clock skew.
4. Exact provider credential formats and provider-specific configuration.
5. Distributed rate-limit technology and thresholds.
6. Problem Details schema and public error codes.
7. Hosting registration API and middleware/authorization integration mechanism.
8. Coverage thresholds and provider execution requirements.

No test should encode an unapproved design assumption as if it were a finalized contract.
