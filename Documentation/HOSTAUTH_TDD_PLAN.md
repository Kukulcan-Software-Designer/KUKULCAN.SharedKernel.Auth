# HostAuth TDD Implementation Plan

**Status:** Proposal — pending explicit approval
**Related documents:** `HOSTAUTH_HTTP_CONTRACTS.md`, `HOSTAUTH_TEST_MATRIX.md`
**Branch:** `FEATURES/Reusable-HTTP-Authentication-Host`
**Implementation status:** Not authorized; this document defines the proposed sequence only.

## 1. Purpose

This plan defines the proposed implementation order for the initial HUMAN authentication and HTTP authorization scope. It follows the repository's required workflow:

**TEST → RED → Source → GREEN → Coverage → Review → PR → merge**

No functional code, middleware, endpoint, Auth contract, or test implementation is authorized by this plan. Every phase remains subject to explicit approval.

## 2. Scope boundaries

### Included

- Local authentication with explicit tenant selection.
- A minimal tenant catalog operation for the local sign-in selector, subject to the approved visibility policy.
- HUMAN access-token issuance.
- JWT validation in consuming product API hosts.
- Trusted request-scoped tenant and HUMAN actor contexts.
- Persisted HUMAN context validation through `IsHumanContextValidAsync`.
- Current RBAC permission evaluation through `IsAuthorizedAsync`.
- HTTP status/error mapping, anti-enumeration, distributed rate limiting, and safe diagnostics.
- Unit, integration, HTTP, security, and operational tests.

### Excluded

- SERVICE and SYSTEM profiles.
- Refresh tokens, advanced sessions, session revocation, and token introspection.
- User registration, password reset, and user lifecycle administration endpoints.
- RBAC administration endpoints.
- Product business endpoints.
- Changes to existing Auth public contracts unless separately designed, justified, and approved.
- Shared multi-product HostAuth deployment.

## 3. Mandatory pre-implementation decisions

Do not start functional implementation until these decisions are closed:

| Gate | Decision | Required outcome |
|------|---------------------------|-----------------------------------------------------------------------------------------------------------------------|
| G-01 | Tenant catalog visibility | **APPROVED / CLOSED:** anonymous clients see active/selectable tenants from the current product deployment only. Inactive/suspended, deleted, internal-only and cross-product tenants are excluded. Public fields are `TenantId` + `DisplayName`; no Auth-membership filtering. See `HOSTAUTH_TENANT_CATALOG_VISIBILITY.md`. |
| G-03 | JWT cryptography | Approve algorithm, key type, storage, key identifier, rotation and rollover. |
| G-04 | JWT lifetime | Approve maximum lifetime and clock skew. |
| G-06 | Rate limiting | Approve distributed coordinator, key strategy, thresholds, partitioning and failure behavior. |
| G-07 | HTTP errors | Approve Problem Details shape and public error codes. |
| G-08 | Hosting integration | Approve DI registration API and middleware/authorization integration mechanism. |
| G-09 | Test gates | Approve coverage targets, provider matrix and CI execution requirements. |

### 3.1 Approved tenant visibility decision (G-01)

The policy in `HOSTAUTH_TENANT_CATALOG_VISIBILITY.md` is approved and closed. This closes the design gate only; it does not authorize implementation of the tenant catalog endpoint or its runtime adapter. Issue #89 owns the query, public DTO and HTTP endpoint; Issue #90 owns resource hardening.

### 3.2 Tenant model to implement after approval

**Local flow**

1. UI requests the tenant catalog.
2. UI displays username/email, password, and required tenant selector.
3. User chooses a tenant.
4. Client sends credentials plus selected `tenantId`.
5. HostAuth establishes the scoped `ITenantContext` from that selection.
6. Auth validates credentials and membership in that tenant.
7. HostAuth validates HUMAN context and issues a token containing that tenant.

The selected tenant is a context request, not an authorization grant. No automatic fallback to another tenant is allowed.

## 4. Project and test organization

Use the existing scaffolded projects:

| Project | Proposed test responsibility |
|------------------------------------------------------|---------------------------------------------------------------------------------------------------------|
| `Source/KUKULCAN.SharedKernel.HostAuth.Hosting` | Reusable bearer validation, trusted contexts, persisted HUMAN validation and authorization integration. |
| `Source/KUKULCAN.SharedKernel.HostAuth` | Executable authentication API, tenant catalog, local token issuance and operational endpoints. |
| `Tests/KUKULCAN.SharedKernel.HostAuth.Hosting.Tests` | Hosting unit/integration/security tests. |
| `Tests/KUKULCAN.SharedKernel.HostAuth.Tests` | HTTP endpoint, token issuance, tenant catalog and executable-host tests. |

Keep existing Auth tests and contracts unchanged unless an independently approved change is required.

## 5. TDD phases

### Phase 0 — Baseline and test harness

**Objective:** establish reproducible baseline before writing functional tests.

- Confirm branch base and cleanly classify all current worktree changes.
- Resolve the pre-existing/unexpected `.agents/skills/fluentassertions/.gitignore` modification before staging anything; do not silently discard it.
- Confirm all four scaffold projects build and are included in the solution.
- Establish deterministic test configuration for clocks, signing keys, tenant fixtures, provider adapters, and database fixtures.
- Confirm how the repository's existing three-provider integration test infrastructure can be reused.

**RED:** no functional test expected yet; baseline tests must demonstrate that the test harness can detect a deliberate failing assertion in a temporary test fixture (do not commit deliberate failure).

**GREEN:** solution builds; existing Auth regression suites pass; new test projects are discoverable and empty of unapproved behavior.

**Exit gate:** baseline recorded and test harness approved.

### Phase 1 — Shared HTTP primitives and configuration validation

**Matrix coverage:** JWT-003/004, ERR-003/008/009, HST-001/002, HTTP-04–10 foundations.

**RED tests first:**
- Required options missing or invalid.
- Canonical GUID claim parsing and duplicate/missing claim rejection.
- Safe public error mapping for known Auth errors, dependency failures, cancellation, and unexpected exceptions.
- Problem Details serialization does not expose internal exception data.
- Correlation identifier propagation.

**GREEN implementation:**
- Options models and startup validation.
- Claim parsing/validation primitives.
- Error classification/mapping primitives.
- Safe response and correlation support.

**Exit criteria:** 100% line/branch coverage for claim parsing and error classification branches; no secret leakage.

### Phase 2 — Local tenant catalog

**Matrix coverage:** CAT-001 through CAT-011; HTTP-02.

**RED tests first:**
- Catalog returns only the approved tenant fields.
- Visibility policy enforced for active/selectable, inactive, suspended, soft-deleted, hard-deleted, internal/administrative-only and cross-product tenant categories, including inclusion of active/selectable tenants with no Auth memberships.
- No persistence metadata, connection details, secrets, or membership information leaks.
- Dependency failure maps to 503.
- Catalog response is bounded, deterministic, and safely serialized.

**GREEN implementation:**
- Approved tenant catalog query/read service.
- Public response DTO.
- `GET /api/v1/auth/tenants` endpoint.
- Configured catalog rate limit.

**Exit criteria:** catalog visibility decision implemented exactly; no cross-product tenant disclosure; tests cover empty, large, and unavailable catalog states.

### Phase 3 — Local authentication with selected tenant

**Matrix coverage:** LOC-001 through LOC-025.

**RED tests first:**
- Request requires email, password, and selected tenant GUID.
- Selected tenant is installed as scoped `ITenantContext` before Auth is invoked.
- Valid credentials and membership yield a HUMAN identity.
- Invalid credentials, unknown user, non-member, inactive/deleted user, inactive actor, invalid actor invariant, and revoked membership fail.
- No fallback to another tenant.
- Client-supplied actor identity/type, roles, or permissions cannot influence the result.
- Cancellation and Auth dependency failure preserve classification.
- Password never appears in logs or responses.

**GREEN implementation:**
- Local request/response DTOs and endpoint.
- Tenant selection validation and request-scoped context establishment.
- Adapter to `LocalAuthenticationService.AuthenticateAsync`.
- Post-authentication `IsHumanContextValidAsync` validation.
- Generic public authentication failure normalization.

**Exit criteria:** all local flow tests pass; no token is issued until Auth membership and HUMAN context checks succeed; tenant A/B isolation proven.

### Phase 4 — HUMAN JWT issuance

**Matrix coverage:** JWT-001 through JWT-024; HTTP-04–06.

**RED tests first:**
- Exact required claims and canonical GUID values.
- No actor type/actor ID, role, or permission claims are trusted for access.
- Issuer/audience, allowed algorithm, key identifier, expiration, issued-at, and unique jti.
- Maximum lifetime and clock-skew boundaries.
- Invalid/missing signing configuration fails startup/readiness; no development fallback outside explicit test configuration.
- Key rotation overlap and retirement behavior.
- Tokens from another product deployment are rejected.

**GREEN implementation:**
- Token issuer abstraction and configured implementation.
- Signing key provider and key identification.
- Claims construction from validated Auth identity and resolved tenant only.
- Configured lifetime and clock handling.

**Exit criteria:** all token contract tests pass; all cryptographic/policy branches covered; no secrets or tokens logged; configuration is product-scoped.

### Phase 5 — Hosting JWT validation and trusted contexts

**Matrix coverage:** HST-001 through HST-012; JWT-003 through JWT-022.

**RED tests first:**
- Bearer extraction and strict signature/issuer/audience/lifetime/algorithm validation.
- Canonical `sub` and `tenant_id` required.
- Tenant context derives only from validated token claim.
- HUMAN actor context derives only from `sub`, with ActorId=UserId.
- Headers, query, and body cannot override tenant or actor.
- Scoped contexts remain isolated across concurrent requests.
- Context established before tenant-scoped downstream services.
- Anonymous endpoint behavior is explicit.

**GREEN implementation:**
- Hosting authentication registration.
- JWT bearer validation options.
- Scoped `ITenantContext` implementation/adapter.
- Scoped `IAuthActorContext` implementation.
- Middleware/endpoint integration in the approved order.

**Exit criteria:** all pipeline and isolation tests pass under parallel requests; malformed tokens and context spoofing fail closed.

### Phase 6 — Persisted HUMAN context and RBAC integration

**Matrix coverage:** AUTHZ-001 through AUTHZ-018; HTTP-10.

**RED tests first:**
- Valid HUMAN persisted context accepted.
- User/actor inactive or deleted, actor type mismatch, ActorId mismatch, or membership removal denied.
- HUMAN context validation always precedes permission evaluation.
- Endpoint permission comes from server-side metadata, not request data or JWT claims.
- Current Auth RBAC result determines access.
- Role revocation, assignment expiry, role/module/permission deactivation affect the next request while JWT remains valid.
- Auth DB unavailable returns 503; no fail-open.
- No stale positive authorization cache.

**GREEN implementation:**
- Hosting authorization integration using `IsHumanContextValidAsync`.
- Permission metadata/policy mechanism for product endpoints.
- Adapter to `IsAuthorizedAsync`.
- Explicit distinction between authentication, invalid HUMAN context, insufficient permission, and dependency failure.

**Exit criteria:** context and RBAC integration tests pass; immediate revocation/expiry proven on all supported database providers.

### Phase 7 — Rate limiting, HTTP hardening, observability and readiness

**Matrix coverage:** RATE-001 through RATE-008, ERR-001 through ERR-014, OPS-001 through OPS-005.

**RED tests first:**
- Distributed local authentication rate limits across multiple instances.
- Coordinator unavailable => fail closed.
- Trusted proxy/IP handling cannot be spoofed.
- Anti-enumeration response parity.
- CORS allowlist and wildcard+credentials rejection.
- Request/body/time limits.
- Readiness reflects mandatory dependencies and signing material.
- Correlation ID propagation and cancellation.
- No passwords, provider credentials, bearer tokens, signing keys, or sensitive provider data in logs.

**GREEN implementation:**
- Distributed limiter adapter and policies.
- CORS/security configuration.
- Safe structured diagnostics and correlation.
- Readiness/health dependency checks.
- Request and outbound provider validation limits.

**Exit criteria:** security and operational matrix passes; outage behavior is deterministic and fail-closed.

### Phase 8 — Cross-provider and end-to-end regression

**Matrix coverage:** all applicable cases in the matrix.

- Run Auth persistence-dependent scenarios against PostgreSQL 16.15, SQL Server 2022 CU14, and MySQL 8.4.13.
- Run end-to-end local authentication flow through real in-memory HTTP pipelines.
- Verify tenant A cannot access tenant B.
- Verify a selected local tenant is validated against persisted membership.
- Verify immediate RBAC revocation/expiry while the token remains unexpired.
- Run all existing Auth test suites without weakening assertions.
- Run Debug and Release builds with warnings treated as errors.
- Generate line and branch coverage reports for both production HostAuth projects.

**Exit criteria:** all tests pass, coverage gates met, no unexplained failures, and documentation matches actual behavior.

## 6. Required test design patterns

- Use injected `TimeProvider` or the repository-approved clock abstraction for deterministic expiration tests.
- Use ephemeral test signing keys and never production key material.
- Use deterministic fake JWT validation/signing dependencies for unit tests; use generated test tokens and ephemeral keys for integration tests.
- Use isolated tenants/users/roles per test to avoid cross-test state leakage.
- Use database integration fixtures for persistence semantics; mocks alone are insufficient for membership/RBAC correctness.
- Assert status, public body shape, headers, and absence of sensitive content in HTTP tests.
- Assert that downstream endpoint code was not executed when authentication/authorization fails.
- Use concurrency tests for scoped context isolation and distributed rate limiting.
- Keep tests behavior-focused; avoid binding tests to internal implementation names where possible.

## 7. Coverage and CI gates

Proposed gates, pending approval:

| Area | Target |
|------------------------------------|--------------------------------------------|
| Security-critical claim parsing | 100% line / 100% branch |
| Tenant/actor context derivation | 100% line / 100% branch |
| HTTP error classification/mapping | 100% line / 100% branch |
| Token validation policy decisions | 100% branch; no unexplained uncovered line |
| Remaining HostAuth production code | ≥95% line / ≥90% branch |
| HTTP/security matrix | 100% of approved required cases passing |
| Existing Auth regression | 100% pass; no baseline regressions |

CI must build the full solution and execute unit, HTTP integration, and provider integration suites. Coverage reports must be retained as CI artifacts and reviewed before any PR is opened.

## 8. Review and Git workflow

1. Keep all work on the issue-specific `FEATURES/...` branch created from `Develop-2`; do not implement this plan directly on a shared integration branch.
2. Work only on the approved phase and its explicitly authorized scope.
3. For each phase: add tests, run them to demonstrate RED, implement the smallest source change, demonstrate GREEN, then measure coverage.
4. Run formatting, analyzers, `git diff --check`, and relevant regression tests.
5. Review the diff for accidental Auth contract changes, secrets, generated files, and unrelated modifications.
6. Present the phase results and obtain authorization before proceeding to any operation outside the current approval.
7. Do not push, open a PR, merge, publish a package, or create a release without explicit authorization.
8. Any Auth public contract change requires its own design and approval before implementation.

## 9. Definition of done

The initial HostAuth HUMAN scope is complete only when:

- All decisions G-01 through G-09 are approved and implemented as specified.
- All approved matrix tests pass.
- Existing Auth regression suites remain green.
- Required coverage gates are met.
- Product deployment configuration and key-management guidance are documented.
- HTTP and Hosting documentation accurately reflects the implementation.
- No SERVICE/SYSTEM, refresh/session, or unrelated features have slipped into scope.
- The user has reviewed and explicitly authorized any PR, merge, package, or release operation.

**No functional implementation is authorized by this plan.** Approval of the matrix and plan is a prerequisite to a separate explicit implementation authorization.
