# KUKULCAN Ecosystem Architecture

## 1. Purpose and status convention

This document describes the architectural position of KUKULCAN.SharedKernel.Auth and its relationship with the reusable components named in the repository README. It distinguishes implemented software from target architecture. A component described as planned may have project scaffolding, but its functional behavior is not yet implemented or released.

Status labels used throughout this documentation:

- **Implemented:** verified in the current Auth source tree or its project references.
- **External dependency:** consumed through a package or service boundary; its internal implementation is outside this repository.
- **Adjacent component:** belongs to the wider KUKULCAN ecosystem but is not a direct Auth dependency.
- **Planned:** approved direction, not yet implemented in this repository.

## 2. Component responsibilities

### 2.1 KUKULCAN.SharedKernel

**Status:** direct package dependency.

Provides common platform abstractions and contracts reused by KUKULCAN libraries, including shared result/error and primitive abstractions. Auth consumes these contracts rather than creating a parallel result or error framework.

Auth does not own the implementation roadmap or internal details of SharedKernel. Its compatibility is governed by the package version declared by the Auth project.

### 2.2 KUKULCAN.SharedKernel.Database

**Status:** direct package dependency.

Provides the common EF Core database infrastructure used by Auth. The AuthDbContext derives from KukulcanDbContextBase and supplies Auth-specific entities, mappings, provider configuration, and persistence invariants.

The shared database layer owns reusable database abstractions such as ITenantContext, IClock, database options, persistence interceptors, and the common context pipeline. Auth supplies the identity and authorization model; it does not introduce a second generic repository or an independent persistence framework.

### 2.3 KUKULCAN.SharedKernel.Auth

**Status:** implemented in this repository.

A .NET 10 class library responsible for reusable identity and security capabilities:

- Local authentication.
- Internal user and tenant-membership persistence.
- Passwordless legacy-account compatibility.
- HUMAN, SERVICE, and SYSTEM audit actor model.
- HUMAN account lifecycle.
- Module, permission, and business-role catalogs.
- Tenant-scoped role assignment, revocation, and historical records.
- Current persisted permission evaluation.
- HUMAN context validation for trusted consuming hosts.
- Identity and security audit records.
- Provider-specific migration projects for PostgreSQL, SQL Server, and MySQL.

Auth is not an ASP.NET Core Web API. It does not own HTTP routes, controllers, token endpoints, HTTP status mapping, or product-specific business rules.

### 2.4 KUKULCAN.SharedKernel.HostAuth

**Status:** scaffolded; functional behavior planned.

HostAuth is a reusable ASP.NET Core host boundary, separate from the Auth class library. Its project scaffolding and test projects are present in the solution, but HTTP endpoints, middleware, JWT validation/issuance and tenant-resolution behavior are not implemented yet. Its dependency direction is HostAuth → Auth; Auth must not depend on HostAuth.

The precise deployment topology, process ownership, tenant isolation, credential boundaries, and whether HostAuth is deployed independently or composed into product hosts must be defined before functional implementation. The current scaffold is not production-ready and does not handle production traffic.

### 2.5 KUKULCAN.SharedKernel.JsonEngine

**Status:** adjacent component.

Provides reusable JSON processing capabilities for KUKULCAN consumers. It is not a direct project or package dependency of Auth in the current source tree. No Auth identity, token, or persistence contract should be described as depending on JsonEngine unless a future project reference explicitly establishes that relationship.

### 2.6 KUKULCAN.SharedKernel.I18N

**Status:** adjacent independent service.

Provides internationalization capabilities as an independently consumed HTTP service. It is not an Auth database or a direct package dependency. Product hosts may compose it alongside Auth without making it part of Auth's authentication or authorization pipeline.

## 3. Dependency and deployment boundaries

The current direct package dependencies declared by the Auth project are:

| Dependency | Current declaration | Purpose |
|------------------------------------------|--------------------:|----------------------------------------|
| KUKULCAN.SharedKernel | 1.0.0 | Shared platform contracts |
| KUKULCAN.SharedKernel.Database | 1.1.0 | Common EF Core database infrastructure |
| Microsoft.EntityFrameworkCore | 10.* | ORM |
| Microsoft.EntityFrameworkCore.Relational | 10.* | Relational persistence |
| Microsoft.Extensions.Identity.Core | 10.* | Password hashing primitives |
|  |

Provider-specific EF Core providers and migrations are isolated in the migration/test projects. The main Auth package is not coupled to a single database engine.

The intended logical composition is:

    Product application (ATLAS, Ixchel, or another consumer)
        |
        +-- product endpoints and business rules
        |
        +-- planned KUKULCAN.SharedKernel.HostAuth
                |
                +-- KUKULCAN.SharedKernel.Auth
                        |
                        +-- KUKULCAN.SharedKernel
                        |
                        +-- KUKULCAN.SharedKernel.Database
                                |
                                +-- PostgreSQL / SQL Server / MySQL

JsonEngine and I18N may be consumed by the wider product architecture, but are not shown as Auth dependencies.

## 4. Responsibility matrix

| Concern | Auth library | HostAuth / consuming host | Product |
|--------------------------------|---------------------------------------------------------------------------|------------------------------------------------|---------------------------------------------------------|
| Local password verification | Implements | Calls and adapts | Defines UX and product flow |
| Local credential verification | Validates the supplied password against the persisted local password hash | Calls Auth and maps the authentication outcome | Defines the sign-in experience and collects credentials |
| Internal user | Owns model and rules | Supplies authenticated context for management | Consumes identity |
| Tenant membership validation | Implements persisted checks | Selects and transports tenant context | Enforces product data boundaries |
| HUMAN context validation | Exposes public contract | Validates JWT and calls Auth | Uses result for protected requests |
| RBAC catalogs and assignments | Owns persistence and rules | Exposes protected administration endpoints | Declares business permission needs |
| JWT creation and signing | Not responsible | Responsible | Defines product token policy with host |
| HTTP status mapping | Not responsible | Responsible | Owns endpoint semantics |
| Product business authorization | Supplies generic RBAC decision | Integrates policy result | Defines business operations |
| Database migrations | Supplies Auth migrations | Deployment orchestration | Owns deployment approval and timing |

## 5. Trust boundaries

1. Auth validates locally supplied credentials against the persisted password hash.
2. A client-supplied email address or tenant identifier does not establish account ownership or tenant membership.
3. The host is responsible for authenticating the HTTP request and constructing trusted tenant and actor context.
4. Auth resolves identity, membership, actor, and authorization state from persisted records.
5. The product remains responsible for protecting its own data and business operations after the shared identity and permission checks.
6. No client-controlled claim may select HUMAN, SERVICE, or SYSTEM actor type.

## 6. Consumer integration sequence

A consuming product should integrate the components in this order:

1. Configure SharedKernel and SharedKernel.Database according to their own versioned contracts.
2. Register Auth services and provider-specific database configuration.
3. Apply the Auth migration set for the selected database engine.
4. Integrate local authentication with the product sign-in flow.
5. Establish a trusted tenant context and actor context at the host boundary.
6. Validate the incoming HUMAN JWT at the host and call IsHumanContextValidAsync.
7. Evaluate the required persisted RBAC permission with IsAuthorizedAsync.
8. Map Auth outcomes to the product's HTTP and application error contracts.
9. Add provider integration tests and host-level JWT tests.

## 7. Architectural invariants

- Auth remains a reusable class library and never references HostAuth.
- HostAuth, when implemented, depends on Auth rather than reversing that dependency.
- Products do not create a parallel user, membership, or RBAC store for the same Auth domain.
- A tenant identifier is not trusted merely because it appears in a request or token; it must match the authenticated context and persisted membership.
- RBAC decisions use persisted state; embedded client claims do not override assignments, revocations, or expiry.
- Provider migrations remain separate and behaviorally equivalent.
- Planned architecture is never represented as shipped functionality.
