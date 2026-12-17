# Testing

## 1. Philosophy

Auth testing is behavior-driven and follows:

    TEST -> RED -> Source -> GREEN -> Coverage -> PR -> merge

Tests specify meaningful identity, authentication, authorization, security, persistence or regression behavior. A test may legitimately be GREEN immediately when it formalizes behavior already implemented; a fabricated RED is not required.

## 2. Test projects

    Tests/
    ├── KUKULCAN.SharedKernel.Auth.UnitTests/
    ├── KUKULCAN.SharedKernel.Auth.PostgreSQL.Integration/
    ├── KUKULCAN.SharedKernel.Auth.SQLServer.Integration/
    └── KUKULCAN.SharedKernel.Auth.MySQL.Integration/

## 3. Unit tests

Unit tests validate deterministic behavior without real database servers or live identity providers. Areas include:
- Local authentication request validation and result composition.
- Password hashing and verification.
- Provider selection and federated authentication orchestration.
- Google, Microsoft and Apple credential validation.
- Issuer, audience, lifetime, signature, signing-key and algorithm validation.
- Missing/invalid claims and malformed metadata.
- HTTP failures and cancellation.
- HUMAN actor and context-resolution rules.
- RBAC code normalization and service behavior.
- Typed failure classification.

External OIDC/JWKS interactions use deterministic HTTP handlers and test metadata.

## 4. Real-provider integration tests

Each supported relational engine has its own integration suite. Tests run against real provider instances/containers rather than substituting an in-memory provider.

They verify:
- Schema and migration behavior.
- Entity relationships, unique indexes, foreign keys and CHECK constraints.
- Tenant membership and isolation.
- User/actor creation and lifecycle.
- Federated identity ownership and active-link uniqueness.
- Role catalogs and role-permission relationships.
- Role assignment, expiry, revocation and historical uniqueness.
- Concurrent duplicate insertion behavior.
- Append-only audit and identity history.
- UTC persistence and round-trips.
- AuthDbContext SaveChanges pipeline behavior.
- Authorization resolution against current persisted state.

## 5. Current consolidated execution evidence

The integrated Auth branch recorded **502/502 passing tests**:

| Suite | Passing |
|---|---:|
| Unit tests | 195 |
| PostgreSQL integration | 108 |
| SQL Server integration | 100 |
| MySQL integration | 99 |
| **Total** | **502** |

These numbers describe the recorded execution for the integrated branch. They are not a guarantee of future executions and do not certify customer production database installations.

## 6. HUMAN context and RBAC regression

Regression coverage verifies:
- IsHumanContextValidAsync checks account, actor, actor type, ActorId = UserId, tenant context and persisted membership.
- Grant and revocation administrative actor validation.
- Existing IsAuthorizedAsync semantics remain unchanged.
- SERVICE actor handling remains separate from HUMAN.
- Expired, revoked and inactive catalog entries do not grant access.
- Multiple active roles combine by permission union.
- Cross-tenant and cross-module permissions do not leak.
- Cancellation and database exceptions propagate.
- No positive authorization cache masks revocation or expiry.

## 7. Federated identity matrix

Provider tests cover:
- Issuer and audience mismatch.
- Expired credential.
- Invalid signature and unsupported algorithm.
- Missing stable subject.
- Invalid or unavailable signing keys.
- Malformed discovery/JWKS metadata.
- Provider HTTP failure.
- Cancellation.
- Existing provider/subject ownership and unknown identity behavior.
- Link/unlink ownership, last-authentication-method protection, history and concurrency.

## 8. Host JWT tests are separate

The Auth library tests its public context and authorization contracts. HTTP middleware, token issuance, signing-key rotation, JWT validation configuration, endpoint behavior and 401/403/503/500 mapping must be tested in each actual consuming host.

The console sample is demonstrative and is not a production host or a substitute for host integration tests.

## 9. TDD and contribution rules

- Add behavior tests before production changes.
- Confirm RED when the behavior is absent.
- Implement the minimum change to reach GREEN.
- Run all affected unit and provider suites.
- Measure coverage and review uncovered security branches.
- Update functional and technical documentation when contracts change.
- Prepare PR evidence in English.
- Do not merge without explicit authorization.

## 10. CI and coverage

CI validates restore, build and test suites. The coverage workflow publishes provider-specific Cobertura artifacts. Coverage is an audit signal and must be read alongside the scenario matrix and provider results.
