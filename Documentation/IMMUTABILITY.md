# Immutability and Historical Integrity

## 1. Purpose

Auth preserves security history so that ownership and authorization changes remain traceable. Immutability is enforced at the service, EF Core context and database levels where applicable.

## 2. Federated identity ownership

AuthFederatedIdentityEntity permanently maps Provider + Subject to one UserId. It cannot be modified or deleted through the normal Auth persistence path. Unlinking does not transfer ownership.

## 3. Federated link history

AuthFederatedIdentityLinkEntity records each link period. A history row cannot be deleted. Its only permitted update is the one-way transition from UnlinkedAtUtc = null to a non-null UTC instant. A new link period requires a new LinkId.

Provider-specific unique indexes prevent more than one active link for the same provider/subject pair.

## 4. Role assignment history

AuthRoleAssignmentEntity preserves each grant. Revocation is a one-way transition that sets RevokedAtUtc, RevokedByActorId and optional RevocationReason. The original assignment values cannot be rewritten or physically deleted through the normal operation path.

A revoked assignment is never reactivated. A later grant creates a new row and GUID. Expired but not revoked assignments continue to occupy the non-revoked uniqueness slot.

## 5. Identity audit events

AuthIdentityAuditEventEntity is append-only. AuthDbContext rejects modification or deletion of tracked audit events. Database permissions and provider protections reinforce the application rule.

## 6. Provider-specific database protection

The database compatibility and migration documents describe provider-specific triggers and indexes. PostgreSQL, SQL Server and MySQL use equivalent rules with engine-specific syntax.

The protection is designed against ordinary application DML and least-privilege runtime accounts. It is not a defense against a privileged database administrator who can disable triggers, alter the schema or bypass the database security boundary.

## 7. User lifecycle

Users are logically deleted and restored; they are not physically removed as part of ordinary account lifecycle. Tenant memberships, federated identity ownership, link history, role assignment history and audit events remain available for integrity and traceability.

## 8. Verification

Tests attempt direct EF modifications and direct SQL changes to historical rows, verify that forbidden changes fail, and confirm that permitted one-way transitions still succeed. All supported providers must preserve equivalent outcomes.
