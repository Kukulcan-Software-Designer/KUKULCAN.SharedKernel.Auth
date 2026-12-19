# HostAuth Configuration

## 1. Purpose and ownership

The executable `KUKULCAN.SharedKernel.HostAuth` owns its HTTP-host configuration. Settings are bound from the product-scoped `HostAuth` configuration section and validated during application startup.

The configuration is deployment-specific. Each independently deployed product must provide its own product identity, issuer, audience, signing-key reference, CORS allowlist, and rate-limit coordinator configuration. Configuration must not be shared across products merely because they use the same HostAuth binaries.

The Auth library remains the authority for persisted users, HUMAN actors, tenant memberships, and RBAC. HostAuth configuration does not replace or override persisted Auth state.

## 2. Startup validation

HostAuth registers `HostAuthOptionsValidator` as an options validator and uses `ValidateOnStart`. Missing or invalid mandatory settings prevent the application from starting and serving requests.

Validation errors identify the affected setting path and a safe reason. They never include the configured value. The validator does not log or expose signing-key material.

There are no built-in development signing keys, default issuers, default audiences, permissive CORS origins, or fail-open rate-limit fallbacks. A deployment must provide its required settings explicitly.

## 3. Configuration schema

All settings below are under the `HostAuth` root section.

| Setting | Required | Validation and responsibility |
|---|---:|---|
| `Product.ProductId` | Yes | Non-empty identifier for this product deployment. |
| `Jwt.Issuer` | Yes | Absolute issuer URI. |
| `Jwt.Audience` | Yes | Non-empty, product-specific audience. |
| `Jwt.SigningKeyReference` | Yes | Absolute hierarchical protected-secret/key reference with an authority and resource path. It must not contain raw key material and cannot use HTTP, HTTPS, file, or data schemes. |
| `Jwt.KeyId` | Yes | Non-empty identifier for the configured signing key. |
| `Jwt.AllowedAlgorithms` | Yes | Non-empty list of unique algorithm identifiers; malformed identifiers and the unsecured `none` algorithm are rejected. The actual allowlist must be approved for the deployment; this configuration issue does not select an algorithm. |
| `Jwt.MaximumLifetimeSeconds` | Yes | Explicit positive maximum token lifetime. No default lifetime is selected here. |
| `Jwt.ClockSkewSeconds` | Yes | Explicit non-negative clock-skew allowance, strictly lower than the configured maximum token lifetime. No default is selected here. |
| `TenantCatalog.CacheDurationSeconds` | No | Zero disables catalog caching; negative values are invalid. No tenant visibility policy is implied. |
| `RateLimiting.Provider` | Yes | Identifier of the configured distributed rate-limit coordinator. |
| `RateLimiting.PermitLimit` | Yes | Explicit positive permit limit. The threshold is deployment policy, not a library default. |
| `RateLimiting.WindowSeconds` | Yes | Explicit positive rate-limit window. |
| `RateLimiting.IsDistributed` | Yes | Must be explicitly `true`; in-memory-only coordination is rejected. |
| `RateLimiting.FailClosed` | Yes | Must be explicitly `true`; coordinator failure must not bypass protection. |
| `Cors.AllowedOrigins` | Yes | Non-empty list of unique, explicit HTTP(S) origins. Wildcards, paths, query strings, fragments, and user-info are rejected. |
| `Cors.AllowCredentials` | Yes | Must be explicitly configured. Credentials are only meaningful with explicitly listed origins. |
| `Diagnostics.CorrelationHeaderName` | Yes | Valid HTTP header name used for correlation. |
| `Diagnostics.IncludeSensitiveDetails` | Yes | Must be explicitly `false`. |

The validator checks configuration shape and safe boundaries. `RateLimiting.IsDistributed` is an explicit deployment declaration; it does not prove that the named provider actually uses a shared backend. Provider registration and availability checks belong to the rate-limiting runtime implementation. The validator also does not retrieve a signing key, select a cryptographic algorithm, or implement token issuance. Those runtime integrations belong to their corresponding implementation milestones.

## 4. Environment-variable binding

ASP.NET Core configuration supports the standard double-underscore environment-variable separator. The corresponding deployment variables use names such as:

- `HostAuth__Product__ProductId`
- `HostAuth__Jwt__Issuer`
- `HostAuth__Jwt__Audience`
- `HostAuth__Jwt__SigningKeyReference`
- `HostAuth__Jwt__KeyId`
- `HostAuth__Jwt__AllowedAlgorithms__0`
- `HostAuth__Jwt__MaximumLifetimeSeconds`
- `HostAuth__Jwt__ClockSkewSeconds`
- `HostAuth__RateLimiting__Provider`
- `HostAuth__RateLimiting__PermitLimit`
- `HostAuth__RateLimiting__WindowSeconds`
- `HostAuth__RateLimiting__IsDistributed`
- `HostAuth__RateLimiting__FailClosed`
- `HostAuth__Cors__AllowedOrigins__0`
- `HostAuth__Cors__AllowCredentials`
- `HostAuth__Diagnostics__CorrelationHeaderName`
- `HostAuth__Diagnostics__IncludeSensitiveDetails`

Array entries use zero-based indexes. Additional origins and algorithms use subsequent indexes.

Secret values must be supplied by an approved protected configuration or secret-management provider. Only a reference to the signing material belongs in `SigningKeyReference`; never place a private key, password, or bearer token in source-controlled JSON, command-line arguments, diagnostic output, or application logs.

## 5. Security decisions deliberately not made here

The following values remain explicit deployment/security decisions and must not be inferred from examples or defaults:

- JWT signing algorithm and key type.
- Signing-key storage implementation, rotation, and rollover policy.
- Maximum access-token lifetime and clock skew.
- Distributed rate-limit technology, partitioning strategy, thresholds, and coordination details.
- Tenant catalog visibility and exposure policy.

The options contract requires the relevant settings where applicable, but it does not silently choose those policies. JWT-T01 through JWT-T11 remain unchanged.

## 6. Test coverage

HostAuth tests cover:

- Complete and missing configuration.
- Invalid issuer and audience values.
- Empty and duplicate algorithm allowlists.
- Token lifetime and clock-skew boundaries.
- Rejection of raw signing-key material and non-protected key references.
- Tenant catalog cache boundaries.
- Distributed rate-limit configuration and fail-closed behavior.
- CORS origin syntax, wildcard rejection, and credentials configuration.
- Correlation header validation and sensitive-diagnostics rejection.
- Startup failure for invalid configuration.
- Absence of configured values from validation diagnostics.
