# KUKULCAN.SharedKernel.Auth

> Reusable .NET 10 identity, authentication, tenant-context and authorization infrastructure for the KUKULCAN ecosystem.

![.NET](https://img.shields.io/badge/.NET-10-blueviolet)
![Version](https://img.shields.io/badge/Version-1.2.0-blue)
![Authentication](https://img.shields.io/badge/Authentication-Local%20Only-blue)
![Authorization](https://img.shields.io/badge/Authorization-RBAC-success)
![Multi--Tenant](https://img.shields.io/badge/Multi--Tenant-Enabled-success)
![Testing](https://img.shields.io/badge/Testing-NUnit-orange)

## 1. Overview

**KUKULCAN.SharedKernel.Auth** is the reusable identity, authentication and authorization component of the KUKULCAN platform. It is a .NET 10 class library designed to be consumed by different products and application hosts, including future ATLAS and Ixchel applications.

It provides a shared security model instead of requiring each product to implement its own user, identity, tenant-membership, role, permission and audit infrastructure.

The library includes:

- Local authentication with email and password, password hashing and verification.
- HUMAN account lifecycle operations, including activation, deactivation, logical deletion and restoration.
- Tenant-scoped role-based access control (RBAC), including module, permission and business-role catalogs.
- Audited role assignment and revocation, with expiry and historical records.
- Runtime permission evaluation against current persisted authorization state.
- The public HUMAN context-validation contract `IsHumanContextValidAsync` for consuming hosts.
- EF Core persistence and provider-specific migrations for PostgreSQL, Microsoft SQL Server and MySQL.
- Unit and real-database integration test suites for all supported providers.

**Version 1.2.0** completes the approved HUMAN context-resolution contract, strengthens HUMAN validation for RBAC grant and revocation operations, adds cross-provider regression coverage and pins the patched cryptography dependency. It builds on the security and database-operational hardening delivered in 1.1.9.

## 2. KUKULCAN ecosystem architecture

KUKULCAN components have distinct responsibilities and are designed to be reused by multiple products. They are not tied to a single application.

### 2.1 Component responsibilities

| Component | Responsibility | Relationship with Auth |
|---|---|---|
| `KUKULCAN.SharedKernel` | Common platform abstractions, result/error contracts and shared primitives. | Direct package dependency. Auth reuses its common contracts rather than defining parallel ones. |
| `KUKULCAN.SharedKernel.Database` | Shared EF Core persistence infrastructure, database abstractions, tenant context and common persistence pipeline capabilities. | Direct package dependency. Auth builds `AuthDbContext` on this infrastructure. |
| `KUKULCAN.SharedKernel.Auth` | Identity, local authentication, persisted tenant membership, HUMAN context validation, RBAC and security audit operations. | This repository and package. |
| `KUKULCAN.SharedKernel.HostAuth` | Scaffolded executable ASP.NET Core host boundary for HTTP authentication flows, JWT handling and integration with Auth. | Separate projects are present in the solution and depend on Auth, not the reverse. Functional endpoints, middleware, JWT handling and tenant-resolution behavior are not implemented yet. |
| `KUKULCAN.SharedKernel.JsonEngine` | Reusable JSON processing capabilities for KUKULCAN consumers. | An adjacent shared component; it is not a direct dependency of the Auth project. |
| `KUKULCAN.SharedKernel.I18N` | Independent internationalization service consumed over HTTP. | An adjacent platform service; it is not an Auth persistence or authentication dependency. |

The intended dependency direction for the identity boundary is:

```text
ATLAS / Ixchel / other KUKULCAN products
                 |
                 v
       Product application host
                 |
                 v
       KUKULCAN.SharedKernel.HostAuth
          (separate ASP.NET Core host)
                 |
                 v
       KUKULCAN.SharedKernel.Auth
          |                  |
          v                  v
 KUKULCAN.SharedKernel   KUKULCAN.SharedKernel.Database
                             |
                             v
                PostgreSQL / SQL Server / MySQL
```

The diagram describes the target composition. HostAuth project scaffolding is included in this solution as an independent host with its own projects and tests. Its functional HTTP authentication, JWT, middleware and tenant-resolution behavior remains unimplemented; it must not be confused with the Auth class library or the console client sample.

### 2.2 Separation of responsibilities

- **Auth library:** owns identity and authorization rules, persisted security state, tenant membership validation, permission evaluation and security-related audit records.
- **HostAuth:** will own the HTTP boundary and host-specific composition, including JWT transport concerns and mapping authentication outcomes to HTTP responses.
- **Product host (ATLAS, Ixchel, etc.):** owns product endpoints, business workflows, product-specific policies and application composition.
- **SharedKernel.Database:** owns common database infrastructure. Auth contributes its own entities, mappings and authentication-specific persistence rules.

The Auth library does not become an ASP.NET Core API and does not own product controllers, routes, HTTP status mapping or application-specific endpoints.

## 3. Identity and actor model

Auth distinguishes an internal user account from the actor that performs an operation.

The persisted actor model includes the following actor types:

| Actor type | Purpose |
|---|---|
| `HUMAN` | Interactive person associated with an internal Auth user. |
| `SERVICE` | Non-human service identity for supported service-to-service authorization scenarios. |
| `SYSTEM` | System identity for controlled internal operations; it is not part of the interactive HUMAN authentication flow. |

For the approved HUMAN identity contract:

- The authenticated subject (`sub`) represents the internal `UserId`.
- The persisted HUMAN actor must satisfy `ActorId = UserId`.
- The account and actor must both be active.
- A logically deleted user is not a valid HUMAN context.
- The user must have a persisted membership in the requested tenant.
- The tenant context supplied to Auth must match the tenant being validated.
- Actor type is determined from trusted persisted state; a client must not establish its actor type by sending a claim.

The first approved JWT integration profile is HUMAN. SERVICE token/profile handling is a separate concern and must not be inferred from HUMAN claims. SYSTEM is not an interactive user profile.

## 4. Authentication

### 4.1 Local authentication

The local flow validates the request, canonicalizes the email, retrieves the local account, verifies the password and checks access to the selected active tenant.

```text
Credentials
    |
    v
LocalAuthenticationService
    |
    v
LocalUserStore
    |
    v
Password verification
    |
    v
Active-tenant membership check
    |
    v
Authenticated user + tenant memberships
```

Email canonicalization uses:

```text
Trim() -> ToLowerInvariant() -> persistence
```

A successful authentication result preserves the user's complete membership collection. The active tenant is the context in which access is evaluated; it does not erase the user's other memberships.

If the account has no membership in the active tenant, Auth returns the controlled failure `Auth.NoTenantAccess`. Password hashes remain inside persistence models and are never exposed in authentication results.

Existing accounts with `PasswordHash = null` remain persisted but cannot authenticate locally until a password is provisioned.

### 4.4 HUMAN account lifecycle

The user-administration service exposes controlled lifecycle operations:

- Deactivate an active HUMAN account.
- Reactivate a non-deleted HUMAN account.
- Logically delete a HUMAN account while preserving related history.
- Restore a logically deleted account in a disabled state.

Restoration is a separately authorized operation. Account activation state and actor activation state are distinct persisted controls; both are considered when validating a HUMAN context.

## 5. JWT HUMAN integration boundary

Auth supplies the persisted identity and authorization contracts required by a consuming host. It does not turn the Auth class library into an HTTP token endpoint.

The approved HUMAN integration separates two responsibilities:

1. **Host responsibility:** validate the incoming JWT cryptographically and enforce its configured issuer, audience, lifetime, signature and other host-level token-validation requirements.
2. **Auth responsibility:** resolve the asserted HUMAN identity against persisted state and confirm that the user and requested tenant still form a valid context.

The public contract is:

```csharp
Task<bool> IsHumanContextValidAsync(
    Guid userId,
    Guid tenantId,
    CancellationToken cancellationToken = default);
```

It is exposed by `IAuthAuthorizationService` and implemented by `AuthAuthorizationService`.

The method validates:

- Non-empty user and tenant identifiers.
- Equality between the requested tenant and the trusted `ITenantContext`.
- An active, non-deleted user account.
- An active persisted actor of type HUMAN.
- The invariant `ActorId = UserId` and the matching persisted `UserId`.
- A persisted membership between that user and tenant.

A mismatch or unavailable persisted context returns `false`; invalid empty identifiers are rejected as argument errors. Database and cancellation failures are not to be misrepresented as a successful context.

### 5.1 Token issuance and validation sequence

```text
User authenticates
       |
       v
Auth resolves internal HUMAN identity
       |
       v
Host confirms requested tenant membership
       |
       v
Host issues a signed HUMAN JWT
       |
       v
Client sends JWT to a protected endpoint
       |
       v
Host validates JWT signature / issuer / audience / lifetime
       |
       v
Host extracts the HUMAN subject and trusted tenant context
       |
       v
Auth.IsHumanContextValidAsync(UserId, TenantId)
       |
       +---- false ----> reject the request
       |
       +---- true -----> continue to authorization
                              |
                              v
                     Auth.IsAuthorizedAsync(...)
```

The host must not trust a client-supplied actor-type claim to convert a HUMAN identity into SERVICE or SYSTEM. The configured audience must be present in the token's `aud` value; an array-valued audience is acceptable only when it contains the configured audience.

HTTP status mapping (for example 401, 403, 503 or 500) belongs to the host integration contract, not to the Auth class library. The host must preserve the distinction between an invalid/unauthorized context and an Auth/database availability failure.

## 6. Role-based access control (RBAC)

Auth provides tenant-scoped RBAC rather than relying only on application-local role strings.

### 6.1 Catalog model

The authorization catalog contains:

- Functional modules.
- Permissions belonging to modules.
- Business roles belonging to modules.
- Role-to-permission relationships.

Catalog codes are normalized centrally and follow the approved uppercase ASCII code convention. Catalog records are deactivated rather than physically deleted, preserving references and history.

### 6.2 Role assignments

Role assignments are scoped to a user and tenant. They support:

- Granting a role to a user in the current tenant.
- Optional UTC expiration.
- Logical revocation with actor and timestamp.
- Historical assignment queries.
- A new immutable assignment identifier for a later regrant.

Expired, revoked or inactive assignments do not grant permissions. A new assignment does not reactivate an old revoked assignment.

### 6.3 Permission evaluation

The public authorization contract is:

```csharp
Task<bool> IsAuthorizedAsync(
    Guid userId,
    Guid tenantId,
    string moduleCode,
    string permissionCode,
    CancellationToken cancellationToken = default);
```

Permission evaluation uses current persisted state. It verifies the user, tenant membership, active module, active role, active permission and an assignment that is neither revoked nor expired.

The effective permission set is the union of permissions granted by all active roles assigned to the user in that tenant. Expiration takes effect when authorization is evaluated; an already-issued JWT does not preserve a permission after its persisted assignment expires or is revoked.

### 6.4 Authorization of administrative operations

Granting and revoking roles are themselves protected operations. Auth validates the persisted actor and its current authorization before allowing a change.

For HUMAN actors, the persisted actor must be active, associated with a valid user, satisfy `ActorId = UserId`, and have the required tenant context and membership. SERVICE handling follows its separate actor rules. SYSTEM is not accepted as an interactive HUMAN administrator.

The implementation preserves the established `IsAuthorizedAsync` contract while adding HUMAN-specific safeguards to role grant and revocation paths.

### 6.5 User administration permissions

The user lifecycle operations are protected by Auth permissions, including:

- `AUTH.USERS.MANAGE` for authorized user-management operations.
- `AUTH.USERS.RESTORE` for restoration of logically deleted users.

Authorization decisions are evaluated from persisted RBAC state rather than from untrusted client declarations.

## 7. Security auditing

Identity and authorization administration operations retain audit history. Relevant records include the target user where applicable, executing actor, UTC occurrence time, operation, result, correlation identifier and reason where supplied.

Protected user lifecycle operations preserve successful and rejected outcomes. Audit writes are coordinated with the corresponding state change so that an operation is not recorded as successful independently of its transaction.

Sensitive credentials, passwords and bearer tokens must not be written to audit records or application logs.

## 8. Persistence and database providers

`AuthDbContext` is built on **KUKULCAN.SharedKernel.Database**. It owns Auth-specific entities, relationships and mappings while reusing the shared database persistence infrastructure.

The Auth persistence model includes:

- Users and tenant memberships.
- Actors and their HUMAN, SERVICE or SYSTEM classification.
- Passwordless legacy account compatibility.
- Identity audit events.
- Modules, permissions and business roles.
- Role-permission relationships.
- Tenant-scoped role assignments and revocation history.

### 8.1 Provider support

| Provider | Auth schema behavior |
|---|---|
| PostgreSQL | Auth tables use the `Auth` schema. |
| Microsoft SQL Server | Auth tables use the `Auth` schema. |
| MySQL | The configured database is used; MySQL treats schemas as databases. |

The main Auth package remains provider-neutral. EF Core migration artifacts are delivered in provider-specific projects/packages:

- `KUKULCAN.SharedKernel.Auth.Migrations.PostgreSQL`
- `KUKULCAN.SharedKernel.Auth.Migrations.SQLServer`
- `KUKULCAN.SharedKernel.Auth.Migrations.MySQL`

Each migration project owns its provider-specific EF Core provider, design-time factory, migrations and model snapshot. Consumers must reference the migration package that matches the configured database provider.

When the persistence model changes, migrations are generated and validated for every affected provider. Previously applied migrations are not edited.

### 8.1.1 Upgrade from 1.2.0 to 2.0.0

Auth 2.0.0 is local-authentication-only. Before upgrading, remove consumer use of federated authentication and account-linking APIs, back up/export any federation records that must be retained, and update the core Auth package and the matching database migration package together to 2.0.0. Existing users with `PasswordHash = NULL` are preserved but cannot sign in until a local password is provisioned through an authorized workflow.

The 2.0.0 migration permanently drops `FederatedIdentities`, `FederatedIdentityLinks` and `IdentityAuditEvents.Provider`. Its `Down` migration can recreate the former schema objects but cannot recover deleted rows. Apply the migration through a controlled deployment process and verify the resulting schema and core identity/RBAC data before enabling the upgraded application. See [Documentation/MIGRATIONS.md](Documentation/MIGRATIONS.md#upgrade-from-auth-120-to-200) for the complete sequence and rollback limitation.

### 8.2 Shared persistence capabilities

Auth inherits the applicable common persistence pipeline from `KUKULCAN.SharedKernel.Database`, including shared database abstractions and the common handling of auditing, soft deletion, immutability, domain events and unit-of-work behavior where configured.

Auth adds domain-specific behavior such as email canonicalization and the persistence rules for identity, tenant membership, RBAC and security audit records.

See [Documentation/PERSISTENCE_PIPELINE.md](Documentation/PERSISTENCE_PIPELINE.md), [Documentation/MIGRATIONS.md](Documentation/MIGRATIONS.md) and [Documentation/DATABASE_COMPATIBILITY.md](Documentation/DATABASE_COMPATIBILITY.md).

## 9. Package and project layout

The solution contains the Auth library, its provider-specific migration projects, a console client sample and independent test suites.

```text
KUKULCAN.SharedKernel.Auth/
├── Source/
│   ├── KUKULCAN.SharedKernel.Auth/
│   │   ├── Administration/
│   │   ├── Authentication/
│   │   │   ├── Local/
│   │   ├── Authorization/
│   │   ├── Entities/
│   │   └── Persistence/
│   ├── KUKULCAN.SharedKernel.Auth.Migrations.PostgreSQL/
│   ├── KUKULCAN.SharedKernel.Auth.Migrations.SQLServer/
│   └── KUKULCAN.SharedKernel.Auth.Migrations.MySQL/
├── SourceClient/
│   └── KUKULCAN.SharedKernel.Auth.Client/   # Interactive console sample; not a production host
├── Tests/
│   ├── KUKULCAN.SharedKernel.Auth.UnitTests/
│   ├── KUKULCAN.SharedKernel.Auth.PostgreSQL.Integration/
│   ├── KUKULCAN.SharedKernel.Auth.SQLServer.Integration/
│   └── KUKULCAN.SharedKernel.Auth.MySQL.Integration/
├── Documentation/
├── .github/workflows/
├── Directory.Build.props
└── KUKULCAN.SharedKernel.Auth.slnx
```

The Auth package and migration packages are distinct from the console client. The console client is a development/example executable and is not the reusable HTTP host planned as `KUKULCAN.SharedKernel.HostAuth`.

## 10. Dependency and configuration model

The Auth library directly references:

- `KUKULCAN.SharedKernel`
- `KUKULCAN.SharedKernel.Database`
- Entity Framework Core 10
- Microsoft.Extensions.Identity.Core 10

The consuming application composes Auth services, stores, trusted tenant/actor contexts and shared infrastructure through dependency injection. Auth validates local passwords against persisted password hashes; external identity-provider validation and account linking are not part of Auth 2.0.0. Auth does not impose a specific web-host configuration model.

Database configuration is supplied through the shared Database contract:

| Environment variable | Purpose |
|---|---|
| `KUKULCAN__DATABASE__PROVIDER` | Selects `PostgresSql`, `SqlServer` or `MySql`. |
| `KUKULCAN__DATABASE__CONNECTIONSTRING` | Connection string for the selected provider. |

Example:

```bash
export KUKULCAN__DATABASE__PROVIDER='PostgresSql'
export KUKULCAN__DATABASE__CONNECTIONSTRING='Host=localhost;Database=KukulcanAuth;Username=...;Password=...;'
```

Connection strings, provider credentials, signing keys and other secrets must be supplied through environment variables or a suitable secret-management system. They must never be committed to source control or written to logs.

The consuming host is responsible for configuring token-signing keys, JWT issuer/audience policy, HTTP endpoints and host-level security settings. Provider-specific Auth migration packages must match the configured database provider.

See [Documentation/CONFIGURATION.md](Documentation/CONFIGURATION.md) for the configuration contract.

## 11. Security boundaries and operational requirements

The following controls are part of the Auth integration boundary:

- Validate local passwords against the persisted Auth account and independently verify membership in the selected tenant.
- Keep password hashes, access tokens, refresh tokens, signing keys and connection secrets out of public results, audit records and logs.
- Validate HUMAN identity and tenant membership from persisted Auth state.
- Do not trust client-supplied actor-type declarations.
- Evaluate authorization using current persisted role assignments and permissions.
- Preserve revocation, expiration and audit history.
- Keep migration privileges separate from normal application runtime privileges.
- Require encrypted database connections and proper server-certificate validation according to the selected provider and deployment environment.
- Preserve meaningful failure classification; an unavailable Auth/database dependency must not be reported as a successful authentication or authorization decision.

The repository's provider compatibility tests establish a development/test baseline. They are not a certification of every customer's production database server, network, certificate chain or privilege configuration.

Report security vulnerabilities privately according to [SECURITY.md](SECURITY.md).

## 12. Testing and verification

The solution uses NUnit unit tests and independent integration suites against real PostgreSQL, Microsoft SQL Server and MySQL providers.

The Auth 2.0.0 local-only branch, including the federation-removal migration assertions across PostgreSQL, SQL Server and MySQL, is validated with:

| Test suite | Result |
|---|---:|
| Unit tests | 80 / 80 |
| PostgreSQL integration | 74 / 74 |
| SQL Server integration | 67 / 67 |
| MySQL integration | 66 / 66 |
| **Total** | **287 / 287** |

The audited coverage for the key authorization contracts was:

| Contract | Line coverage | Branch coverage |
|---|---:|---:|
| `IsHumanContextValidAsync` | 100% | 100% |
| `AuthorizeActorForGrantAsync` | 100% | 100% |
| `AuthorizeActorForRevocationAsync` | 100% | 100% |
| `IsAuthorizedAsync` | 95.74% | 80% |

The Release build and dependency audit were also validated for the merged change set. Coverage is used as an audit signal; tests are not added solely to inflate a percentage.

### Build and test

```bash
dotnet restore KUKULCAN.SharedKernel.Auth.slnx
dotnet build KUKULCAN.SharedKernel.Auth.slnx --no-restore --configuration Release

dotnet test Tests/KUKULCAN.SharedKernel.Auth.UnitTests/KUKULCAN.SharedKernel.Auth.UnitTests.csproj --no-build --configuration Release
dotnet test Tests/KUKULCAN.SharedKernel.Auth.PostgreSQL.Integration/KUKULCAN.SharedKernel.Auth.PostgreSQL.Integration.csproj --no-build --configuration Release
dotnet test Tests/KUKULCAN.SharedKernel.Auth.SQLServer.Integration/KUKULCAN.SharedKernel.Auth.SQLServer.Integration.csproj --no-build --configuration Release
dotnet test Tests/KUKULCAN.SharedKernel.Auth.MySQL.Integration/KUKULCAN.SharedKernel.Auth.MySQL.Integration.csproj --no-build --configuration Release
```

The repository follows this TDD sequence:

```text
TEST -> RED -> Source -> GREEN -> Coverage -> PR -> merge
```

See [TESTS-Auditoria-Coverage.md](TESTS-Auditoria-Coverage.md) and [Documentation/TESTING.md](Documentation/TESTING.md).

## 13. Documentation index

The detailed documentation is organized by architecture, identity, authorization, persistence and verification. The functional specifications are maintained in Spanish and English.

### Architecture and ecosystem

- [Documentation/README.md](Documentation/README.md) — complete technical and functional documentation index.
- [Documentation/ECOSYSTEM_ARCHITECTURE.md](Documentation/ECOSYSTEM_ARCHITECTURE.md) — responsibilities and dependency direction for SharedKernel, Database, Auth, planned HostAuth, JsonEngine and I18N.
- [Documentation/ARCHITECTURE.md](Documentation/ARCHITECTURE.md) — Auth implementation boundaries, flows and consuming-host responsibilities.
- [Documentation/ARCHITECTURE_DECISIONS.md](Documentation/ARCHITECTURE_DECISIONS.md) — accepted architectural decisions and rationale.

### Identity, authentication and actors

- [Documentation/IDENTITY_AND_AUTHENTICATION.md](Documentation/IDENTITY_AND_AUTHENTICATION.md) — local authentication, password hashing and passwordless-account compatibility.
- [Documentation/ACTORS_AND_USER_LIFECYCLE.md](Documentation/ACTORS_AND_USER_LIFECYCLE.md) — HUMAN/SERVICE/SYSTEM actors and account lifecycle.
- [Documentation/PUBLIC_API_AND_ERROR_CONTRACTS.md](Documentation/PUBLIC_API_AND_ERROR_CONTRACTS.md) — public interfaces, method contracts and failure semantics.

### Tenant, RBAC and JWT

- [Documentation/TENANCY.md](Documentation/TENANCY.md) — tenant context, membership and isolation.
- [Documentation/RBAC_AND_AUTHORIZATION.md](Documentation/RBAC_AND_AUTHORIZATION.md) — catalogs, assignments, delegation, expiry, revocation and permission evaluation.
- [Documentation/JWT_HUMAN_INTEGRATION.md](Documentation/JWT_HUMAN_INTEGRATION.md) — approved HUMAN claims, host validation and Auth context resolution.

### Persistence and database operations

- [Documentation/CONFIGURATION.md](Documentation/CONFIGURATION.md) — package dependencies, configuration and dependency-injection boundaries.
- [Documentation/PERSISTENCE_PIPELINE.md](Documentation/PERSISTENCE_PIPELINE.md) — AuthDbContext and shared persistence integration.
- [Documentation/MIGRATIONS.md](Documentation/MIGRATIONS.md) — provider-specific migration workflow.
- [Documentation/DATABASE_COMPATIBILITY.md](Documentation/DATABASE_COMPATIBILITY.md) — database baselines, privileges and deployment requirements.
- [Documentation/AUDITING.md](Documentation/AUDITING.md) — security audit records and actor attribution.
- [Documentation/DOMAIN_EVENTS.md](Documentation/DOMAIN_EVENTS.md) — integration with the shared domain-event pipeline.
- [Documentation/IMMUTABILITY.md](Documentation/IMMUTABILITY.md) — append-only records and historical integrity.

### Functional specifications

- [Documentation/Functional/Diseno_Funcional_KUKULCAN_SharedKernel_Auth.docx](Documentation/Functional/Diseno_Funcional_KUKULCAN_SharedKernel_Auth.docx) — Spanish functional design, version 1.6.
- [Documentation/Functional/Functional_Design_KUKULCAN_SharedKernel_Auth.docx](Documentation/Functional/Functional_Design_KUKULCAN_SharedKernel_Auth.docx) — English functional design, version 1.6.
- [Documentation/Functional/RBAC_Relational_Design_and_TDD_Matrix.md](Documentation/Functional/RBAC_Relational_Design_and_TDD_Matrix.md) — relational RBAC model and scenario-level TDD matrix.
- [Documentation/Functional/Phase1_Technical_Audit_Closure.md](Documentation/Functional/Phase1_Technical_Audit_Closure.md) — operational security audit evidence and limitations.

### Quality, release and contribution

- [Documentation/TESTING.md](Documentation/TESTING.md) — unit and provider integration test strategy, including HUMAN/RBAC regression.
- [Documentation/COVERAGE.md](Documentation/COVERAGE.md) — measured coverage and interpretation.
- [TESTS-Auditoria-Coverage.md](TESTS-Auditoria-Coverage.md) — detailed coverage audit.
- [CHANGELOG.md](CHANGELOG.md) — change history.
- [CONTRIBUTING.md](CONTRIBUTING.md) — contribution workflow.
- [ROADMAP.md](ROADMAP.md) — planned work.
- [SECURITY.md](SECURITY.md) — security reporting.
- [SUPPORT.md](SUPPORT.md) — support information.

## 14. License

See [LICENSE](LICENSE) for the applicable GNU General Public License terms.
