# Identity and Authentication

## 1. Scope

KUKULCAN.SharedKernel.Auth 2.0.0 supports local username/email and password authentication only. External identity-provider authentication, credential validation, identity linking and provider-subject persistence are not part of this package. The consuming host owns HTTP transport and product JWT issuance/validation.

## 2. Internal identity model

Auth maintains an internal HUMAN identity independent of its tenant memberships. The persisted model includes `AuthUserEntity`, `AuthTenantMembershipEntity`, `AuthActorEntity` and identity audit records. A user has a stable internal `UserId`; tenant membership is persisted independently and checked for the selected tenant.

`AuthUserEntity.PasswordHash` remains nullable for compatibility with existing records. A null hash means the account has no usable local password: it is retained and can participate in account lifecycle, membership, actor and audit operations, but local authentication rejects it with `Auth.InvalidCredentials` without invoking the password hasher. The account must receive a local password through an approved provisioning/reset workflow before it can sign in. No password is synthesized and no account is deleted or silently migrated.

## 3. Local authentication

### 3.1 Public request and result

`LocalAuthenticationRequest` contains `Email` and `Password`. `LocalAuthenticationService.AuthenticateAsync` returns the internal `UserId`, canonical email and complete tenant membership collection. Password hashes and persistence-only fields are never returned.

### 3.2 Processing sequence

1. Validate the request and required values.
2. Canonicalize email using `Trim()` followed by `ToLowerInvariant()`.
3. Resolve the persisted local user through `ILocalUserStore`.
4. Reject missing, inactive, deleted, actor-inactive or passwordless accounts as `Auth.InvalidCredentials`.
5. Verify the submitted password using `IPasswordHasher`.
6. Require tenant membership/access for the active `ITenantContext`; no other tenant is substituted.
7. Return the internal identity and its complete membership collection.

The tenant selected by a client is a context selection, not proof of membership. Auth independently validates the persisted membership for that exact tenant.

### 3.3 Password hashing and passwordless compatibility

Password hashing is encapsulated behind `IPasswordHasher` and implemented by `PasswordHasher`. Consumers must use Auth rather than compare hashes themselves.

- Never log or return submitted passwords or stored hashes.
- Preserve nullable `PasswordHash` in the database model and existing rows.
- A null hash is not an authentication method and must never be passed to `Verify`.
- Passwordless legacy accounts remain persisted but cannot authenticate until a local password is established through a separately authorized workflow.
- Password changes and account lifecycle transitions must preserve audit and transactional requirements.

## 4. Authentication failure semantics

Controlled failures use shared `Result` values. Current authentication errors include `Auth.InvalidCredentials` and `Auth.NoTenantAccess`. Missing, inactive, deleted, actor-inactive, passwordless and incorrect-password accounts are rejected without account enumeration. Cancellation and infrastructure failures must not be converted into successful authentication results.

The consuming host applies the approved anti-enumeration policy and HTTP status mapping while preserving internal diagnostics.

## 5. Consumer responsibilities

The consumer must register the local Auth services, supply the active `ITenantContext`, supply `IAuthActorContext` only from trusted authenticated host state, keep secrets out of logs, and implement HTTP response mapping and product JWT behavior at the host boundary. Auth does not validate external-provider credentials or issue product access tokens.
