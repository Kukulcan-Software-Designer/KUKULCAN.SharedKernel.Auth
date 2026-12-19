# Actor Model and HUMAN Account Lifecycle

## 1. Purpose

Auth separates the internal user account from the actor that performs an operation. The actor is used for trusted operation attribution and audit relationships.

## 2. Actor types

AuthActorType defines three persisted actor kinds:

| Type | Meaning | Interactive HUMAN JWT profile |
|---------|---------------------------------------------------------------------------|-----------------------------------------|
| HUMAN | Person authenticated by a consuming host and associated with an Auth user | Supported |
| SERVICE | Authenticated application or automation service | Not covered by the first HUMAN contract |
| SYSTEM | Internal Auth operation | Not an interactive user profile |

The client cannot select an actor type by sending a claim or request field. The host must authenticate the identity and populate IAuthActorContext from trusted state.

## 3. HUMAN invariants

For a HUMAN actor:

- AuthUserEntity.UserId is the internal user identifier.
- AuthActorEntity.UserId is populated with that same identifier.
- AuthActorEntity.ActorId equals AuthActorEntity.UserId.
- The account and actor must both be active.
- The user must not be logically deleted.
- A persisted membership must exist for the requested tenant.
- The tenant being evaluated must equal the trusted ITenantContext tenant.

AuthDbContext creates the corresponding HUMAN actor when a new Auth user is persisted, within the same SaveChanges operation. The relationship is protected by uniqueness and relational constraints.

## 4. SERVICE and SYSTEM boundaries

SERVICE and SYSTEM actors have no associated UserId; their persisted ActorId is independent of a HUMAN account. SERVICE actors are used for trusted service-to-service administrative operations where explicitly supported. The host is responsible for authenticating the service and supplying its persisted actor identifier through IAuthActorContext.

SYSTEM is reserved for internal operations. It is not accepted as an interactive user administrator in the role-assignment path. The HUMAN JWT contract does not define SERVICE or SYSTEM claims or token semantics; those require separate profiles and approval.

## 5. User lifecycle contract

IAuthUserAdministrationService exposes:

- DeactivateAsync(userId, reason, cancellationToken)
- ReactivateAsync(userId, reason, cancellationToken)
- DeleteAsync(userId, reason, cancellationToken)
- RestoreAsync(userId, reason, cancellationToken)

Lifecycle operations distinguish account activation from actor activation. A user can be inactive while the historical actor record remains. Both states are considered by HUMAN context validation.

### Deactivation

Disables the account for authentication and prevents its use as a valid HUMAN context. It does not physically delete the user or historical relationships.

### Reactivation

Re-enables a non-deleted account. It does not restore a logically deleted account and does not create a new identity.

### Logical deletion

Sets the account's logical deletion state while retaining user, tenant, actor, assignment and audit history. Physical deletion is not the normal lifecycle operation.

### Restoration

Restores a logically deleted account in a disabled state. It requires the separately approved AUTH.USERS.RESTORE permission. The account must be explicitly reactivated afterward if it is to authenticate.

## 6. Authorization and auditing

User administration operations require a persisted active HUMAN administrator in the current tenant. AUTH.USERS.MANAGE covers ordinary lifecycle operations; AUTH.USERS.RESTORE is required for restoration. The service validates the actor through IAuthActorContext and IAuthAuthorizationService; SERVICE and SYSTEM actors are not accepted as HUMAN account administrators.

Operations and controlled rejected attempts are audited with the target UserId where applicable, trusted executing ActorId, UTC timestamp, result, operation and reason where supplied. State changes and their audit records are committed atomically.

## 7. HUMAN context invalidation

A previously issued JWT does not override current account state. The host must call IsHumanContextValidAsync during protected request processing according to its integration design. Deactivation, logical deletion, actor deactivation, or loss of tenant membership causes the persisted HUMAN context check to fail.

## 8. Consumer responsibilities

The host must establish authenticated actor context, protect lifecycle endpoints, enforce tenant selection and HTTP response mapping, and must never accept ActorId directly from an untrusted request body or query string.
