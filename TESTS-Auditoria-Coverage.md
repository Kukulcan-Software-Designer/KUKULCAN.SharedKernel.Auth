# Tests — Coverage Audit

## Purpose

This document defines how **KUKULCAN.SharedKernel.Auth 2.0.0** audits test quality, behavior coverage and execution coverage across local authentication, persisted identity/context, tenant isolation, RBAC and audit integrity.

The objective is not to maximize a coverage percentage artificially. Coverage is an audit signal combined with the functional and security test matrix.

## Test Architecture

### Auth unit tests

`Tests/KUKULCAN.SharedKernel.Auth.UnitTests` validates deterministic behavior without a real database.

Coverage includes:

- Local authentication request validation and result composition.
- Email canonicalization and local user lookup.
- Password hashing and verification, including invalid credentials and passwordless accounts.
- Account activation, actor state and logical deletion constraints.
- Tenant membership validation and `Auth.NoTenantAccess` behavior.
- HUMAN actor/context invariants.
- RBAC code normalization, role assignment, revocation and authorization decisions.
- Audit contracts, cancellation and typed failure classification.

### Real-provider integration tests

Authentication persistence is validated independently against SQL Server, PostgreSQL and MySQL using the real `KUKULCAN.SharedKernel.Database` infrastructure.

The suites validate:

- Schema creation and provider-specific migration behavior.
- User, actor and tenant-membership persistence.
- Foreign keys, unique constraints and tenant isolation.
- Active-tenant access and complete membership retrieval.
- Email canonicalization and synchronous/asynchronous persistence.
- Passwordless-account persistence and local authentication behavior.
- RBAC catalogs, role assignments, expiry, revocation and historical uniqueness.
- Append-only identity audit and authorization resolution.

## Current Test Matrix

The latest full Auth 2.0.0 solution execution passed 287/287 tests after adding explicit migration assertions for all three database engines.

| Test project | Previously verified passing |
|---|---:|
| Unit tests | 80 |
| PostgreSQL integration | 74 |
| SQL Server integration | 67 |
| MySQL integration | 66 |
| **Total** | **287** |

The two HostAuth test projects currently contain scaffolding only and do not contribute functional test cases to this Auth total.

## Multi-Tenant Audit

The tests verify that:

1. Successful local authentication returns all persisted tenant memberships.
2. `Auth.NoTenantAccess` is returned when the selected active tenant is not a persisted membership.
3. Users cannot inherit another user's memberships.
4. Persistence queries respect the active tenant context.
5. Authentication stores can reconstruct complete memberships when required.
6. Switching the active tenant does not retain stale context.
7. Membership changes persist correctly.

## AuthDbContext Audit

`AuthDbContext` canonicalizes added and modified `AuthUserEntity` email addresses using:

```csharp
Email = Email.Trim().ToLowerInvariant();
```

The integration suites cover synchronous and asynchronous persistence, modifications and real database round-trips across the three providers.

## TDD Relationship

The repository follows:

```text
TEST → RED → Source → GREEN → Coverage → PR → merge
```

A RED test is meaningful only when it specifies behavior missing from production code. If production code already satisfies a newly formalized behavior, the test may be immediately GREEN. Production code must not be changed to manufacture RED.

## Coverage Method

`.github/workflows/coverage.yml` uses Cobertura and restores/builds the solution, runs Auth unit tests plus PostgreSQL, SQL Server and MySQL integration tests with coverage, and publishes one Cobertura artifact per test project.

Production coverage includes only `KUKULCAN.SharedKernel.Auth` and excludes test assemblies and compiler-generated code.

## Coverage Interpretation

Coverage must be interpreted by behavior, not percentage alone. Priority is given to branches controlling local credential acceptance, passwordless-account handling, persisted tenant membership, HUMAN context validation, RBAC authorization, revocation/expiry, audit integrity and provider-specific migrations.

## What Must Not Be Done

Do not add tests solely to increase coverage. Avoid duplicate tests without additional contract, trivial accessor-only tests, fabricated invalid states solely for defensive branches, mocks replacing real persistence in integration tests, live external-provider calls or arbitrary global coverage thresholds.

## Project File Audit

The four Auth test projects rely on implicit SDK compilation. No `<Compile Remove>` or `<Compile Update>` entries are present in their project files. The HostAuth test projects are separate scaffolding projects and currently contain no discovered functional tests.

## Coverage Conclusion

The Auth 2.0.0 test contract covers local authentication, persisted identity/context, tenant isolation, RBAC and audit integrity. Any new tests should be introduced when a new behavior, security requirement, persistence rule or regression requires them.
