# Domain Events

## 1. Scope and ownership

Auth participates in the domain-event infrastructure supplied by KUKULCAN.SharedKernel.Database. AuthDbContext receives IDomainEventDispatcher and derives from KukulcanDbContextBase.

Auth does not introduce a second event-dispatch mechanism. The common dispatch implementation, ordering and delivery guarantees are owned by the shared database/domain-event components.

## 2. Persistence relationship

The Auth persistence path is:

1. Apply Auth-specific preparation and validation.
2. Delegate to KukulcanDbContextBase.
3. Execute the shared persistence pipeline and EF Core save.
4. Dispatch eligible domain events according to the shared pipeline contract.

The common event dispatcher must not report a persisted state transition before the underlying persistence operation succeeds.

## 3. Auth domain concepts

Auth entities represent user, membership, federated identity, role assignment, actor and catalog state. A domain event should represent a meaningful domain transition rather than merely mirror a database row update.

Potential event concepts include user lifecycle transitions, membership changes and federated identity link changes. This list is conceptual: consumers must not assume a named public event type exists unless it is exposed by the package API.

Identity audit events are persisted security records and are not interchangeable with domain-event dispatch. Audit records capture who performed an operation and its outcome; domain events communicate a domain transition to interested components.

## 4. Failure semantics

The Auth layer delegates dispatcher failure semantics to KUKULCAN.SharedKernel.Database. Consumers must preserve the shared contract and must not assume that a failed persistence or dispatch operation succeeded.

Security-critical audit writes described in AUDITING.md are transactionally coordinated with their state changes and remain distinct from the general domain-event pipeline.

## 5. Testing responsibility

Auth tests verify Auth-specific event publication only where a public Auth event contract exists. Generic dispatch mechanics and cross-cutting event guarantees belong to the shared database/domain-event test suites.
