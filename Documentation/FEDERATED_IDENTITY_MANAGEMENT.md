# Federated Identity Ownership and Link History

## 1. Purpose

This document defines the persistent ownership model and the rules implemented by Auth for linking and unlinking external provider identities to internal HUMAN accounts.

## 2. Two-level persistence model

Auth separates permanent ownership from the periods during which a link is active.

### AuthFederatedIdentityEntity

Represents the permanent mapping:

- Provider
- Subject
- UserId

The provider/subject pair is unique and permanently belongs to one internal UserId. It cannot be reassigned to another user after unlinking.

### AuthFederatedIdentityLinkEntity

Represents one link period:

- LinkId
- Provider and Subject
- LinkedAtUtc
- UnlinkedAtUtc (null while active)

Each new binding creates a new LinkId. Historical rows are retained. The active-link uniqueness rule prevents more than one active period for a provider/subject pair.

## 3. Link flow

1. Resolve the current actor from IAuthActorContext.
2. Require an active persisted HUMAN actor whose ActorId equals UserId.
3. Require an active, non-deleted internal user.
4. Resolve the requested provider implementation.
5. Validate the supplied external credential through that provider.
6. Extract and validate the provider's stable subject.
7. Enter a serializable database transaction.
8. Find the permanent provider/subject owner.
9. Reject if the owner is a different UserId.
10. Reject if an active link already exists.
11. Create the permanent ownership row when this is the first binding.
12. Append a new active link-history row.
13. Append the successful audit event.
14. Commit the transaction and return the new LinkId.

The link service does not use email equality as an ownership mechanism.

## 4. Unlink flow

1. Resolve the current trusted HUMAN actor and verify its persisted state.
2. Find the active link by LinkId and ensure its permanent owner is the current user.
3. Determine whether a local password exists.
4. Determine whether another federated link remains active.
5. Reject the operation if it would leave the account without an authentication method.
6. Set UnlinkedAtUtc once; do not delete the link row or ownership row.
7. Append the successful audit event in the same transaction.
8. Commit.

The history is append-only except for the one-way transition that sets the unlink timestamp.

## 5. Concurrency and provider behavior

Link operations use serializable transaction semantics and database uniqueness constraints. Application checks alone are not sufficient to prevent races. Provider-specific indexes enforce one active link per provider/subject:

- PostgreSQL and SQL Server use filtered unique indexes.
- MySQL uses a generated nullable active marker and a unique index.

The migration and database compatibility documents define the corresponding provider-specific implementation and deployment requirements.

## 6. Failure and audit semantics

The management API exposes typed failures for:

- Current actor unavailable or not HUMAN.
- External identity unavailable or invalid.
- Provider/subject already owned by another user or already actively linked.
- Link unavailable to the current user.
- Unlink would remove the last authentication method.

Successful and controlled rejected operations are audited. Audit failure must not be interpreted as a successful state change. Credentials and bearer tokens are never included in the audit record.

## 7. Host security requirements

The host must authenticate the HUMAN session before calling LinkAsync or UnlinkAsync, populate IAuthActorContext from that trusted identity, enforce recent reauthentication according to the host's security policy, apply anti-CSRF protections where relevant, and map typed failures to safe public responses.

The permanent ownership rule is enforced by Auth and the database; it must not be weakened by host-level email matching or account-merge logic.
