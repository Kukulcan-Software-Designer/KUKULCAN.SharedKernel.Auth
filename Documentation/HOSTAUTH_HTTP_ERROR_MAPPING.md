# HostAuth HTTP Error Mapping and Correlation Diagnostics

## Purpose

`KUKULCAN.SharedKernel.HostAuth.Hosting` provides reusable HTTP failure handling for HostAuth and consuming ASP.NET Core product hosts. The middleware emits RFC 9457 Problem Details for classified exceptions; the registration also enables status-code pages for empty 400, 401, 403, 500, and 503 responses (including authentication/authorization challenges). It keeps internal exception information out of public responses, preserves cancellation, and attaches a validated correlation identifier to every response.

## Registration

Register the middleware early in the pipeline so it surrounds the components whose failures must be mapped:

```csharp
var app = builder.Build();
app.UseHostAuthProblemDetails();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
```

The HostAuth executable registers this middleware immediately after building the application. Product hosts can use the same `UseHostAuthProblemDetails` extension from `KUKULCAN.SharedKernel.HostAuth.Hosting`. The status-code-page integration preserves existing challenge headers such as `WWW-Authenticate`; it only writes a body when the downstream response is an eligible empty error response.

## Public Problem Details contract

The response content type is `application/problem+json; charset=utf-8`. The standard members are:

- `type`: `about:blank`.
- `title`: a stable generic title for the public failure category.
- `status`: the HTTP status code.
- `detail`: a generic description that does not contain exception or provider information.
- `instance`: the request path, without query-string values.
- `code`: a stable, non-sensitive public error code.
- `correlationId`: the identifier also returned in the `X-Correlation-ID` response header.

The status-code-page integration uses the same public codes for eligible empty status responses: 400 → `invalid_request`, 401 → `authentication_failed`, 403 → `access_denied`, 500 → `internal_error`, and 503 → `dependency_unavailable`.

Error responses set `Cache-Control: no-store`.

| Internal classification | HTTP | Public code | Public meaning |
|-------------------------|-----:|--------------------------|------------------------------------------------------------------------------------------------------------------------|
| `InvalidCredentials` | 401 | `authentication_failed` | Credentials could not be validated. The response does not distinguish an unknown account from an incorrect credential. |
| `InvalidContext` | 403 | `access_denied` | The HUMAN identity is not valid for the selected tenant. |
| `Forbidden` | 403 | `access_denied` | The identity lacks the required permission. |
| `DependencyUnavailable` | 503 | `dependency_unavailable` | A required Auth or security dependency is unavailable. |
| `InvalidRequest` | 400 | `invalid_request` | The request representation cannot be processed. |
| Unclassified failure | 500 | `internal_error` | The server could not complete the request. |

Known Auth authorization exceptions are classified without exposing their messages:

- `AuthTenantContextMismatchException`, `AuthTenantMembershipException`, and `AuthActorUnavailableException` map to `InvalidContext`.
- The remaining `AuthAuthorizationException` family maps to `Forbidden`.
- `DbException`, `TimeoutException`, `HttpRequestException`, `IOException`, and `SocketException` (including wrapped/aggregate inner failures) map to `DependencyUnavailable`.

Authentication service controlled results such as `Auth.InvalidCredentials` must be translated by the endpoint/application adapter into `HostAuthFailureException(HostAuthFailureKind.InvalidCredentials, ...)`. A missing/invalid HUMAN context or a denied permission must be classified explicitly rather than inferred from arbitrary exception messages. Dependency failures should retain their 503 classification; they must not be flattened into authentication or authorization failures.

`HostAuthFailureException` messages and inner exceptions are diagnostic-only. The middleware never copies them, exception types, stack traces, SQL, provider responses, connection strings, credentials, or signing information into the response.

## Correlation identifier

- Header: `X-Correlation-ID`.
- A single inbound value is propagated only when it is 1–128 ASCII characters from `[A-Za-z0-9._-]`.
- Missing, duplicated, oversized, or malformed values are replaced with the ASP.NET Core request trace identifier when valid, otherwise a generated GUID.
- The selected value is placed in `HttpContext.TraceIdentifier`, `HttpContext.Items[HostAuthProblemDetailsMiddleware.CorrelationItemKey]`, the response header, and the Problem Details extension.
- The middleware creates a logging scope containing `CorrelationId`.

The middleware logs the HTTP operation category, outcome/classification, HTTP method where applicable, elapsed time, and correlation identifier. Exception objects are retained only in protected server-side diagnostics. Request bodies, query strings, credentials, bearer tokens, and signing material are not logged by this middleware.

## Cancellation and response lifecycle

`OperationCanceledException` and derived cancellation exceptions are logged as cancellation and rethrown. They are never converted to 401, 403, 500, or a successful response. If an exception occurs after the response has started, the middleware logs the failure and rethrows because a replacement Problem Details document can no longer be written safely.

## Scope

This middleware supplies reusable error and correlation primitives. It does not create authentication endpoints, alter Auth contracts, decide tenant membership, perform RBAC, or introduce refresh/session behavior. Callers remain responsible for translating controlled application/Auth results into the explicit `HostAuthFailureKind` values.
