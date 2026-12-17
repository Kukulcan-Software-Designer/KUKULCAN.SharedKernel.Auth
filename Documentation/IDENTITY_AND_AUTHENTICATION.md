# Identity and Authentication

## 1. Scope

This document describes the implemented identity model and the local and federated authentication contracts in KUKULCAN.SharedKernel.Auth. It covers the library boundary, not the HTTP endpoint design of a consuming host.

## 2. Internal identity model

Auth maintains an internal user identifier independent of the authentication method.

The principal persisted records are:

| Record | Responsibility |
|---|---|
| AuthUserEntity | Internal HUMAN user, canonical email, optional local password hash, account activation and logical deletion state |
| AuthTenantMembershipEntity | Relationship between an internal user and a tenant |
| AuthActorEntity | Trusted operation/audit actor associated with a HUMAN, SERVICE, or SYSTEM identity |
| AuthFederatedIdentityEntity | Permanent ownership mapping from provider + subject to internal UserId |
| AuthFederatedIdentityLinkEntity | Historical period during which a provider identity is actively linked |

A federated-only account is valid and may have PasswordHash = null. The presence of an email address does not make an external identity the owner of an internal account.

## 3. Local authentication

### 3.1 Public request and result

The local flow uses LocalAuthenticationRequest containing Email and Password. The service is LocalAuthenticationService.AuthenticateAsync.

The authenticated result contains the internal user identity and the user's complete tenant-membership collection. Password hashes and persistence-only fields are not returned.

### 3.2 Processing sequence

1. Validate that the request and its required values are present.
2. Canonicalize the email using Trim followed by ToLowerInvariant.
3. Locate the local user through ILocalUserStore.
4. Verify the supplied password against the stored hash through IPasswordHasher.
5. Check that the account is active and eligible for authentication.
6. Confirm membership in the active ITenantContext tenant.
7. Return the authenticated internal identity and all memberships.
8. Return the controlled Auth.NoTenantAccess result when the user has no membership in the active tenant.

The active tenant is the context for the current operation. It does not replace or filter away the user's other memberships from the returned identity.

### 3.3 Password hashing

Password hashing is encapsulated behind IPasswordHasher and implemented by PasswordHasher using the Microsoft Identity password-hashing abstraction. Consumers must use the Auth service rather than compare hashes themselves.

Rules:

- Never log or return the submitted password or stored hash.
- Do not use the hash as a user identifier.
- Do not assume that federated-only users have a local password.
- Password changes and account lifecycle transitions must preserve audit and transactional requirements.
- Hash format and verification behavior must be treated as an implementation detail of the versioned Auth package.

## 4. Federated authentication

### 4.1 Provider model

FederatedAuthenticationRequest contains a provider identifier and an external credential. IFederatedAuthenticationProvider validates the provider-specific credential and returns a FederatedIdentity containing provider, stable subject, and optional email.

The implementation includes Google, Microsoft, and Apple provider validators/adapters.

| Provider | Stable external subject |
|---|---|
| Google | sub |
| Microsoft | tid:oid |
| Apple | sub |

The provider and subject pair, not email, is the stable external identity key.

### 4.2 Credential validation

Provider validators are responsible for validating the external credential before resolving an internal user. Validation includes the applicable issuer, audience, expiry/lifetime, signature, signing-key and supported-algorithm checks. Provider metadata and signing keys are resolved through the configured HTTP and metadata infrastructure.

Invalid credentials and provider-validation failures are returned through the federated authentication result contract. Cancellation is propagated rather than converted into a successful authentication.

### 4.3 Identity resolution

After provider validation:

1. Normalize the provider identifier to the registered provider.
2. Extract the stable subject from the validated credential.
3. Resolve the persisted provider/subject association.
4. Require the association to point to an existing internal UserId.
5. Return the internal authenticated identity and its tenant memberships.
6. Apply the same active-tenant membership requirement as the local flow.

An unknown provider/subject pair does not auto-create an Auth user. Auth does not link accounts by matching email addresses.

## 5. Federated identity linking and unlinking

The management contract is IAuthFederatedIdentityManagementService:

- LinkAsync(FederatedAuthenticationRequest) validates the external credential and links it to the currently authenticated HUMAN account.
- UnlinkAsync(Guid linkId) ends one active link belonging to the currently authenticated HUMAN account.

The host must populate IAuthActorContext from a trusted authenticated HUMAN identity. The library independently verifies the persisted actor and user state.

### 5.1 Ownership rules

- A provider/subject pair has permanent ownership by one internal UserId.
- An identity owned by another UserId cannot be claimed.
- Unlinking does not release ownership for transfer to another user.
- At most one active link period exists for a provider/subject pair.
- A later link for the same owner creates a new link-history record and identifier.
- The last usable authentication method cannot be unlinked.
- A local password is optional when another valid federated method remains.

### 5.2 Transaction and audit behavior

Linking and unlinking use a serializable transaction and persist the link-history change with its identity audit event. The service records successful and controlled rejected operations. Audit events include operation, result, UTC occurrence time, actor/user when resolved, provider where applicable, correlation identifier, and a reason/classification.

The library requires an authenticated HUMAN actor. A consuming host should additionally enforce its approved recent-reauthentication policy before exposing link-management operations; the host must not treat a client-provided actor identifier as proof of reauthentication.

## 6. Authentication failure semantics

The authentication services return shared Result values for controlled authentication failures. Current error codes include:

- Auth.InvalidCredentials: missing, inactive, deleted or otherwise unusable local/federated account, or invalid local password.
- Auth.NoTenantAccess: the user has no memberships or does not have access to the active tenant.
- Auth.UnsupportedFederatedProvider: the requested provider is not registered.
- Auth.FederatedIdentityNotLinked: the validated provider/subject pair has no persisted internal-user association.
- Auth.FederatedProviderMismatch: the identity returned by a provider does not match the requested provider.

Provider credential validators may return their own classified validation failures. Cancellation and infrastructure failures must not be converted into a successful authentication result.

Public host responses must not disclose whether an arbitrary email address or external identity belongs to an account. The host applies the approved anti-enumeration policy while preserving useful internal diagnostics.

The library's typed result and exception contracts must be preserved internally. Invalid credentials, unknown federated association, inactive account, missing tenant membership, unsupported provider, cancellation and infrastructure failure are distinct internal conditions even when the host intentionally maps some controlled failures to a generic public response.

## 7. Consumer responsibilities

The consumer must:

- Register the Auth services and provider validators.
- Configure provider client identifiers, allowed issuers/audiences and HTTP metadata access through protected configuration.
- Supply ITenantContext for the active tenant.
- Supply IAuthActorContext only from trusted authenticated host state.
- Keep secrets, credentials and password hashes out of logs and audit payloads.
- Perform HTTP response mapping and anti-enumeration behavior at the host boundary.
- Add host integration tests for credential flow, tenant selection and failure mapping.
