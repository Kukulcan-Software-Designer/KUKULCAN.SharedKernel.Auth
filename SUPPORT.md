# Support

**KUKULCAN.SharedKernel.Auth 2.0.0** provides reusable identity and security infrastructure for the KUKULCAN ecosystem. Authentication in this release is local username/email and password authentication only.

## Before Asking for Help

Review [README.md](README.md), [CONTRIBUTING.md](CONTRIBUTING.md), [SECURITY.md](SECURITY.md), [CHANGELOG.md](CHANGELOG.md), [ROADMAP.md](ROADMAP.md), [TESTS-Auditoria-Coverage.md](TESTS-Auditoria-Coverage.md) and existing Issues/Discussions.

Verify that the problem is reproducible on a supported .NET 10 environment.

## Reporting Bugs

Use GitHub Issues for reproducible defects that are not security vulnerabilities.

Include, when applicable:

- repository commit or package version;
- .NET SDK version;
- operating system;
- database provider/version;
- complete exception and stack trace;
- expected and actual behavior;
- minimal reproduction;
- whether the issue concerns local credential validation, tenant membership, account lifecycle, RBAC or migration behavior.

Never include passwords, password hashes, bearer tokens, signing keys or connection-string credentials.

## Architectural Questions

Use GitHub Discussions for local authentication, passwordless legacy-account handling, tenant membership, RBAC, KUKULCAN.SharedKernel integration, KUKULCAN.SharedKernel.Database integration, SQL Server/PostgreSQL/MySQL integration, TDD/test architecture and consuming-host/JWT boundaries.

## Feature Requests

Explain the problem, desired behavior, why the current API is insufficient, why it belongs in the shared authentication component, and its security, multi-tenant and compatibility implications.

New behavior should normally be specified with an executable test before production implementation.

## Out of Scope

Auth 2.0.0 does not implement federated authentication, external identity-provider validation, external account linking or third-party identity-provider administration. It also does not provide application-specific business rules, application-specific user-management workflows, database administration, unrelated ASP.NET Core configuration or general C#/.NET troubleshooting.

The library is not an HTTP API host and does not issue or sign product JWTs.

## Security

Security vulnerabilities must follow [SECURITY.md](SECURITY.md), not public Issues or Discussions.
