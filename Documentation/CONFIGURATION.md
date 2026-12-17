# Configuration

## 1. Scope and ownership

KUKULCAN.SharedKernel.Auth is a .NET 10 class library. It does not define an ASP.NET Core application configuration section, HTTP endpoints, JWT signing keys or product-host middleware.

The consuming host owns dependency injection, configuration sources, secret storage, HTTP token validation and response mapping. Auth consumes shared database abstractions and provider-specific identity configuration.

## 2. Direct package dependencies

The Auth project currently declares:

| Package | Version declaration | Purpose |
|---|---:|---|
| KUKULCAN.SharedKernel | 1.0.0 | Shared platform contracts |
| KUKULCAN.SharedKernel.Database | 1.1.0 | Common EF Core database infrastructure |
| Microsoft.EntityFrameworkCore | 10.* | ORM |
| Microsoft.EntityFrameworkCore.Relational | 10.* | Relational features |
| Microsoft.Extensions.Identity.Core | 10.* | Password hashing abstraction |
| Microsoft.Bcl.Cryptography | 10.0.16 | Patched cryptography dependency pin |
| System.IdentityModel.Tokens.Jwt | 8.23.0 | JWT-related validation support for external credentials |

Provider-specific EF Core providers are referenced by the corresponding migration and integration-test projects. JsonEngine and I18N are not direct dependencies of Auth. HostAuth is planned and is not a current package dependency.

## 3. Database configuration

Auth persistence uses configuration supplied by KUKULCAN.SharedKernel.Database. The canonical environment-variable contract is:

| Variable | Purpose | Example |
|---|---|---|
| KUKULCAN__DATABASE__PROVIDER | Selects the engine | PostgresSql, SqlServer, MySql |
| KUKULCAN__DATABASE__CONNECTIONSTRING | Connection string for the selected database | Provider-specific connection string |

Example for PostgreSQL:

    export KUKULCAN__DATABASE__PROVIDER='PostgresSql'
    export KUKULCAN__DATABASE__CONNECTIONSTRING='Host=localhost;Database=KukulcanAuth;Username=...;Password=...;'

These names are shared by runtime configuration, provider migration design-time factories and cross-platform configuration scripts. Do not use legacy variable names.

Keep connection strings and credentials outside source control. Use environment variables or an approved secret-management system.

## 4. Required shared infrastructure

The consuming host must provide and configure:

- AuthDbContext with the selected provider.
- KukulcanDatabaseOptions and the matching connection string.
- ITenantContext for the active tenant.
- IClock for deterministic UTC decisions.
- IDomainEventDispatcher through the shared persistence infrastructure.
- The provider-specific migration assembly/package.
- IAuthActorContext populated from trusted authenticated host state for actor-sensitive operations.

The host must not populate tenant or actor context directly from untrusted request fields.

## 5. Local authentication

Local authentication uses LocalAuthenticationService, ILocalUserStore and IPasswordHasher. The default password hasher is supplied by Auth. Consumers must not compare password hashes independently or expose PasswordHash in API responses.

The active tenant is read through ITenantContext. A missing membership produces the controlled Auth.NoTenantAccess result.

## 6. Federated authentication

Google, Microsoft and Apple provider validators require provider client identifiers and an HttpClient capable of retrieving provider OIDC metadata and JWKS.

Configure:
- Expected provider client ID / audience.
- Trusted issuer policy.
- Provider-specific credential validation settings.
- HTTP transport, timeout and resilience settings.
- Outbound network access to the provider's metadata and signing-key endpoints.

Provider metadata and JWKS are security inputs. The validators must verify the retrieved issuer and signing keys before accepting a credential. Do not disable issuer, audience, lifetime or signature validation to work around provider configuration errors.

## 7. Actor context

IAuthActorContext exposes ActorId. The host resolves it from a validated authenticated identity:

- HUMAN: ActorId equals the internal UserId.
- SERVICE: ActorId identifies the persisted SERVICE actor.
- SYSTEM: reserved for internal operations.

Never accept ActorId as an authoritative value from a query string, route value, request body or arbitrary JWT claim.

## 8. JWT and HTTP configuration

The Auth library does not issue or sign the product JWT. The consuming host configures its own:
- Trusted issuer(s).
- Configured audience.
- Signing and validation keys.
- Allowed signing algorithms.
- Token lifetime and clock-skew policy.
- Required claim cardinality and GUID format.
- Middleware and endpoint authorization.
- HTTP mapping for authentication, denial, dependency unavailability and unexpected failures.

See [JWT_HUMAN_INTEGRATION.md](JWT_HUMAN_INTEGRATION.md) for the approved HUMAN claim contract and sequence.

## 9. Dependency injection and package composition

The consumer composes AuthDbContext, local/federated stores, password hashing, provider validators, provider adapters, user administration, federated identity management, catalog administration, role assignment and authorization services.

The migration package must match the configured provider:
- KUKULCAN.SharedKernel.Auth.Migrations.PostgreSQL
- KUKULCAN.SharedKernel.Auth.Migrations.SQLServer
- KUKULCAN.SharedKernel.Auth.Migrations.MySQL

At runtime AuthDbContext selects the migration assembly using KukulcanDatabaseOptions.Provider. The application must reference the correct migration package before invoking Database.MigrateAsync().

## 10. Operational security

- Use separate migration and runtime database identities.
- Grant runtime accounts only the permissions required by the Auth application.
- Protect connection strings, provider credentials and signing keys.
- Do not log passwords, hashes, provider credentials, bearer tokens or signing keys.
- Require encrypted database connections and validate the server certificate according to the selected provider and deployment environment.
- Follow the approved MySQL transport policy; do not assume that MySQL mutual TLS is part of the Auth contract.
- Fail closed when required authentication/authorization infrastructure is unavailable.
- Keep provider-specific deployment and rollback evidence with the release.

See DATABASE_COMPATIBILITY.md for the tested development baseline, MySQL binary logging and DEFINER requirements, provider-specific privileges, and deployment/rollback procedures.
