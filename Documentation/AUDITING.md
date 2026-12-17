# Auditing

## 1. Scope

Auth records the actor and outcome of security-sensitive identity and authorization administration. Audit data is separate from application diagnostic logs and must not contain credentials or bearer tokens.

## 2. Audit actor

AuthActorEntity represents HUMAN, SERVICE or SYSTEM. IAuthActorContext supplies the trusted ActorId for an operation. The host must derive it from authenticated infrastructure, never from a client-controlled request field.

For HUMAN, ActorId = UserId and the persisted actor must be active. SERVICE has its own persisted actor identifier. SYSTEM is reserved for internal operations.

## 3. Identity audit events

AuthIdentityAuditEventEntity stores:
- EventId.
- Optional UserId and ActorId when resolved.
- Operation and result.
- OccurredAtUtc.
- Optional provider.
- CorrelationId.
- Optional reason/classification.

Events are append-only. They are inserted in the same transaction as the state transition where the operation requires atomic audit evidence.

## 4. Audited operations

The Auth implementation records identity-management events including federated identity linking and unlinking and HUMAN user lifecycle operations. Controlled rejected outcomes are recorded where the operation contract requires it.

Role assignment history is also auditable through AuthRoleAssignmentEntity: the granting actor and timestamp, optional reason, revoking actor and timestamp, and optional revocation reason are persisted with the assignment record.

## 5. Atomicity and failure

A successful state change must not be committed without its corresponding required audit record. Audit insertion must not independently claim success when the business operation rolls back.

If the audit write fails, the operation must fail rather than report success. Infrastructure exceptions remain visible to the host.

## 6. Data minimization

Never persist or log:
- Plain-text passwords.
- Password hashes in audit payloads.
- Federated access/ID tokens or raw provider credentials.
- Application bearer JWTs or signing keys.
- Unnecessary personal profile data.

Audit reasons should be short, operationally useful, and validated against the field length constraints.

## 7. Retention and access

Audit history is retained as part of the Auth security record. Access to audit data must be restricted by database privileges and consuming-host authorization. Retention, archival and regulatory deletion policies must be defined by the product/data owner without breaking required integrity and legal obligations.

## 8. Testing

Tests verify actor attribution, UTC timestamps, success/rejection results, atomicity with state changes, append-only behavior, and absence of secrets in audit payloads. See [IMMUTABILITY.md](IMMUTABILITY.md).
