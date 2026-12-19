# KUKULCAN.SharedKernel.Auth Documentation

This directory contains the technical documentation for the .NET 10 Auth class library and the functional documentation that defines its approved behavior. The root repository README is the high-level product and ecosystem overview; the documents below provide the implementation and contract detail.

## 1. Ecosystem and architecture

- [ECOSYSTEM_ARCHITECTURE.md](ECOSYSTEM_ARCHITECTURE.md) — responsibilities and dependency direction for SharedKernel, Database, Auth, planned HostAuth, JsonEngine and I18N.
- [ARCHITECTURE.md](ARCHITECTURE.md) — Auth component boundaries, data flow and consuming-host responsibilities.
- [ARCHITECTURE_DECISIONS.md](ARCHITECTURE_DECISIONS.md) — accepted architectural decisions and rationale.

## 2. Identity and authentication

- [IDENTITY_AND_AUTHENTICATION.md](IDENTITY_AND_AUTHENTICATION.md) — internal identity model, local authentication, password hashing and provider validation.
- [ACTORS_AND_USER_LIFECYCLE.md](ACTORS_AND_USER_LIFECYCLE.md) — HUMAN/SERVICE/SYSTEM actor model and user activation, deletion and restoration.
- [JWT_HUMAN_INTEGRATION.md](JWT_HUMAN_INTEGRATION.md) — approved HUMAN JWT claims, host validation sequence, Auth context validation and HTTP failure mapping.
- [PUBLIC_API_AND_ERROR_CONTRACTS.md](PUBLIC_API_AND_ERROR_CONTRACTS.md) — public service contracts, signatures, results and exception families.
- [HOSTAUTH_TENANT_CATALOG_VISIBILITY.md](HOSTAUTH_TENANT_CATALOG_VISIBILITY.md) — approved G-01 / HTTP-02 tenant visibility policy and policy-to-test traceability.

## 3. Authorization and tenant isolation

- [RBAC_AND_AUTHORIZATION.md](RBAC_AND_AUTHORIZATION.md) — catalog model, code grammar, role assignment, delegation, expiry, revocation and permission evaluation.
- [TENANCY.md](TENANCY.md) — tenant context, membership validation, query filters and tenant isolation.

## 4. Persistence and database operations

- [PERSISTENCE_PIPELINE.md](PERSISTENCE_PIPELINE.md) — AuthDbContext, common database pipeline, normalization and actor creation.
- [AUDITING.md](AUDITING.md) — identity audit events and assignment/lifecycle attribution.
- [DOMAIN_EVENTS.md](DOMAIN_EVENTS.md) — integration with the shared domain-event pipeline.
- [IMMUTABILITY.md](IMMUTABILITY.md) — append-only audit and identity history, one-way state transitions and provider protections.
- [MIGRATIONS.md](MIGRATIONS.md) — provider-specific EF Core migration projects and deployment workflow.
- [DATABASE_COMPATIBILITY.md](DATABASE_COMPATIBILITY.md) — tested engine baselines, privileges, MySQL DEFINER/binary logging, deployment and rollback.
- [CONFIGURATION.md](CONFIGURATION.md) — package dependencies, database-provider configuration and dependency injection.

## 5. Verification

- [TESTING.md](TESTING.md) — unit and real-provider integration test strategy, regression coverage and TDD workflow.
- [COVERAGE.md](COVERAGE.md) — measured coverage, interpretation and coverage priorities.

## 6. Functional specifications

- [Functional/Diseno_Funcional_KUKULCAN_SharedKernel_Auth.docx](Functional/Diseno_Funcional_KUKULCAN_SharedKernel_Auth.docx) — authoritative Spanish functional design, version 1.6.
- [Functional/Functional_Design_KUKULCAN_SharedKernel_Auth.docx](Functional/Functional_Design_KUKULCAN_SharedKernel_Auth.docx) — English functional design, version 1.6.
- [Functional/RBAC_Relational_Design_and_TDD_Matrix.md](Functional/RBAC_Relational_Design_and_TDD_Matrix.md) — detailed relational model, provider constraints and scenario-level RBAC TDD matrix.
- [Functional/Phase1_Technical_Audit_Closure.md](Functional/Phase1_Technical_Audit_Closure.md) — operational security audit evidence and limitations.

## 7. Status and authority

The implementation status is based on the current Auth source tree, project references, migration projects and test evidence. Functional approval alone does not imply implementation. HostAuth project scaffolding is present, but its functional HTTP/JWT behavior remains pending and must not be interpreted as shipped functionality.

The functional design describes expected behavior. The public C# interfaces and implementation in the released package are authoritative for exact signatures and runtime behavior. Provider migration and deployment details are authoritative in the migration and database compatibility documents.
