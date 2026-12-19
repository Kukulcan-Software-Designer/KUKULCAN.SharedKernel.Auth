# HostAuth Tenant Catalog Visibility Policy

**Decision:** G-01 / HTTP-02
**Status:** Approved
**Approval evidence:** Explicit product-owner approval in the project conversation for Issue #88.
**Scope:** Anonymous, pre-authentication tenant catalog used by the local sign-in selector.

## 1. Decision

The tenant catalog returns only tenants that are both **active and selectable** in the authoritative catalog for the **current product deployment**.

The catalog excludes:

- Inactive tenants.
- Suspended tenants.
- Soft-deleted tenants.
- Hard-deleted tenants (which are naturally absent from the authoritative active catalog).
- Internal or administrative-only tenants that are not intended for customer selection.
- Tenants belonging to another product or deployment.

An active/selectable tenant is included even if it has no Auth users or memberships. The catalog is not personalized to the unauthenticated caller and must never filter its results using Auth memberships.

## 2. Public response contract

The only permitted public fields are:

| Field | Contract |
|---|---|
| `TenantId` | Stable tenant GUID used for explicit tenant selection. |
| `DisplayName` | Safe, human-readable public name for the selector. |

The response must not expose tenant database metadata, connection strings, credentials, routing details, internal identifiers, lifecycle metadata, memberships, users, actors, roles, permissions, or other internal tenant properties.

Display names are untrusted text and must be safely serialized/encoded by the HTTP implementation. This decision does not authorize markup interpretation in the client.

## 3. Ownership and enforcement boundary

The consuming product owns its tenant catalog and lifecycle. Auth does not own a `Tenants` table and does not become the source of tenant lifecycle truth.

The product-specific `IHostAuthTenantCatalog` adapter is responsible for:

1. Querying only the authoritative catalog for its own product deployment.
2. Returning only active/selectable records.
3. Excluding inactive, suspended, deleted and internal/administrative-only records.
4. Preventing records from another product/deployment from entering the result.
5. Projecting each result to `TenantId` and `DisplayName` only.

No new Auth persistence entity, database table, schema, or migration is implied. The concrete lifecycle flags and query predicates are defined by the consuming product's catalog implementation, not invented in HostAuth or Auth.

## 4. Security invariants

- Listing is pre-authentication and does not require or imply an Auth identity.
- Listing is not restricted to the eventual user's Auth memberships.
- A tenant selection is only a requested context; it grants no access.
- On login, HostAuth rechecks that the selected tenant remains present and selectable in the authoritative catalog.
- Auth independently validates credentials and persisted membership for that exact tenant.
- HostAuth/Auth must not fall back to another tenant if the selected tenant is unavailable or the user is not a member.
- Product/deployment isolation is enforced by the catalog source/adapter, not by trusting a client-supplied product or tenant identifier.

## 5. Policy-to-test traceability

| Tenant category / property | Decision | Acceptance test |
|---|---|---|
| Active and selectable in current deployment | Include | CAT-002 |
| Inactive | Exclude | CAT-003 |
| Suspended | Exclude | CAT-003 |
| Soft-deleted | Exclude | CAT-004 |
| Hard-deleted | Exclude / absent from active catalog | CAT-004 |
| Internal/administrative-only | Exclude | CAT-005 |
| Other product/deployment | Exclude | CAT-006 |
| Active/selectable with no Auth users or memberships | Include | CAT-007 |
| Public projection contains only `TenantId` and `DisplayName` | Enforce | CAT-001, CAT-008 |
| Unsafe display text | Serialize safely as text | CAT-011 |

Additional operational acceptance scenarios remain in the catalog matrix:

- Dependency outage must return 503, not an empty success (CAT-009).
- Configured rate limits must be enforced without bypass (CAT-010).

The matrix is maintained in `HOSTAUTH_TEST_MATRIX.md`. These are future behavioral acceptance tests for Issue #89; this decision issue records their required outcomes and does not implement the endpoint or adapter.

## 6. Consequences and non-goals

This policy intentionally makes a limited amount of tenant-identifying information available to anonymous clients so the local login UI can present a tenant selector. It does not expose membership information and does not weaken tenant authorization.

This decision does not specify pagination, caching, rate-limit thresholds, abuse monitoring, catalog schema, or product-specific lifecycle field names. Those concerns remain assigned to the corresponding implementation/security work, particularly Issue #90 for resource hardening.

## 7. Related contracts

- `HOSTAUTH_HTTP_CONTRACTS.md` — public HTTP and tenant-selection contract (G-01 / HTTP-02).
- `HOSTAUTH_INTERNAL_CONTRACTS.md` — tenant catalog ownership and `IHostAuthTenantCatalog` boundary.
- `HOSTAUTH_TDD_PLAN.md` — closed G-01 gate and implementation sequencing.
- `HOSTAUTH_TEST_MATRIX.md` — CAT acceptance tests and traceability.
