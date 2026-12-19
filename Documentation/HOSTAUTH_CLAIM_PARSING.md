# HostAuth HUMAN Claim Parsing

## Purpose

`KUKULCAN.SharedKernel.HostAuth.Hosting` exposes a small, deterministic parser for the identity claims required by the initial HUMAN token profile. The parser is a boundary primitive: it extracts the persisted Auth user identifier and the exact tenant selected for the token, but it does not authenticate a token or authorize an operation.

## Required claims

| Claim | Cardinality | Required value |
| --- | --- | --- |
| `sub` | Exactly one | Non-empty Auth `UserId`, canonical lowercase GUID in `D` format. |
| `tenant_id` | Exactly one | Non-empty selected `TenantId`, canonical lowercase GUID in `D` format. |

The parser rejects a missing claim, more than one occurrence (including repeated identical values), malformed GUID text, non-canonical representations, and `Guid.Empty`. Claim cardinality is evaluated across all identities in the supplied `ClaimsPrincipal`; splitting claims across identities does not bypass duplicate detection.

## Trust boundaries

- `HumanIdentityClaimsParser` reads only the exact `sub` and `tenant_id` claim types.
- Client-supplied `actor_type`, `actor_id`, role, and permission claims are not parsed or used to construct the result.
- The parsed HumanIdentityClaims.ActorId is a derived property equal to UserId; therefore ActorId = UserId remains the only supported HUMAN mapping. A client-supplied actor_id can never override this value.
- This parser does not validate JWT signatures, issuer, audience, lifetime, algorithm, or persisted Auth state. Those checks remain separate host/token-validation and Auth authorization responsibilities.
- A successful parse does not establish tenant membership and does not grant any permission. HostAuth must still call Auth's persisted HUMAN-context validation and, when needed, persisted RBAC authorization.

## API

```csharp
HumanIdentityClaimsParser.TryParse(
    ClaimsPrincipal? principal,
    out HumanIdentityClaims? identity);
```

The method returns `false` and a null result for any invalid or ambiguous claim set. It does not throw for malformed input and does not expose partially parsed identifiers.

The host must preserve the exact JWT claim names when constructing the principal supplied to this parser. Claim-name translation or alias fallback is intentionally not performed here.