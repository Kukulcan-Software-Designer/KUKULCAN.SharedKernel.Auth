# Persistence Pipeline

## 1. Overview

AuthDbContext derives from KukulcanDbContextBase in KUKULCAN.SharedKernel.Database. The base class and shared pipeline own common persistence behavior; Auth adds identity, authorization and historical-integrity rules.

AuthDbContext receives:
- KukulcanDatabaseOptions.
- ITenantContext.
- IClock.
- IDomainEventDispatcher.
- Optional SlowQueryInterceptor.

The Auth library does not introduce a parallel generic repository or unit-of-work framework.

## 2. Auth persistence model

AuthDbContext exposes DbSets for:

- Users.
- TenantMemberships.
- FederatedIdentities.
- FederatedIdentityLinks.
- Modules.
- Permissions.
- BusinessRoles.
- BusinessRolePermissions.
- RoleAssignments.
- Actors.
- IdentityAuditEvents.

Tenant itself is not owned by Auth. TenantId is a reference to the tenant identity owned by the consuming application.

## 3. SaveChanges processing

Auth overrides synchronous and asynchronous SaveChanges paths. Before delegating to the shared base pipeline, it applies Auth-specific invariants:

1. Canonicalize changed AuthUserEntity.Email values using Trim and ToLowerInvariant.
2. Normalize module, permission and business-role codes through AuthCodeNormalizer.
3. Create a HUMAN actor for each newly added Auth user when no actor has been attached; ActorId and UserId are equal.
4. Reject modifications or deletions of identity audit events.
5. Reject modifications or deletions of permanent federated identity ownership.
6. Reject deletion of federated link-history rows and permit only the one-way update that sets UnlinkedAtUtc from null to a value.
7. Delegate to KukulcanDbContextBase and the shared EF Core persistence pipeline.

Synchronous and asynchronous overloads apply the same invariants. Cancellation tokens are passed through to the asynchronous pipeline.

## 4. Pipeline boundary

    AuthDbContext.SaveChanges / SaveChangesAsync
        |
        +-- Auth email and code normalization
        |
        +-- HUMAN actor creation
        |
        +-- append-only and one-way history checks
        |
        v
    KukulcanDbContextBase
        |
        +-- shared persistence abstractions/interceptors
        +-- tenant-aware behavior
        +-- shared audit/immutability/domain-event facilities
        |
        v
    EF Core provider
        |
        v
    PostgreSQL / SQL Server / MySQL

The exact cross-cutting implementation and ordering are owned by KUKULCAN.SharedKernel.Database. Auth documentation describes only the Auth-specific extension points.

## 5. Email and catalog normalization

For changed user rows:

    Email = Email.Trim().ToLowerInvariant();

For module, permission and role codes, AuthCodeNormalizer enforces the canonical uppercase ASCII grammar and a maximum length of 128 characters. Invalid input is rejected before persistence.

Normalization is applied at the persistence boundary as well as by the catalog service, preventing alternate entry paths from storing non-canonical values.

## 6. HUMAN actor creation

When a new AuthUserEntity is added and no actor is attached, AuthDbContext creates an AuthActorEntity with:
- ActorId = UserId.
- UserId = UserId.
- ActorType = HUMAN.
- Active state.
- Stable generated actor code.

User and actor are persisted through the same SaveChanges operation. The database enforces at most one HUMAN actor per UserId.

## 7. Tenant behavior

Auth relies on ITenantContext and the common database tenant-aware pipeline. Security-sensitive operations also include explicit tenant predicates and validate membership.

Some authentication flows must reconstruct all memberships for a known internal identity. Such complete-membership retrieval is a deliberate authentication requirement and must not be generalized into an arbitrary tenant-filter bypass.

## 8. Relational invariants

The model and provider migrations enforce:
- Unique canonical user email.
- User/tenant membership relationships.
- Permanent provider/subject ownership.
- One active federated link period per provider/subject.
- Role-permission relationships within one module.
- Role assignments referencing a valid user/tenant membership.
- At most one non-revoked assignment for a user/tenant/role tuple.
- Paired revocation actor and timestamp.
- Actor/user relationships and HUMAN uniqueness.
- Append-only identity audit and permanent history.

## 9. Provider schema behavior

PostgreSQL and SQL Server use the Auth schema. MySQL stores the Auth tables in the configured database because MySQL schemas are databases; the model does not add a separate Auth schema.

The main Auth project contains the EF model. Separate migration projects contain provider-specific migrations, design-time factories and snapshots.

## 10. Testing

The three real-provider integration suites verify normalization, actor creation, relational constraints, concurrent uniqueness, historical immutability, UTC round-trips, migration lifecycle and tenant isolation. A passing test on one provider is not evidence that the other providers behave identically.

See [MIGRATIONS.md](MIGRATIONS.md), [DATABASE_COMPATIBILITY.md](DATABASE_COMPATIBILITY.md) and [IMMUTABILITY.md](IMMUTABILITY.md).
