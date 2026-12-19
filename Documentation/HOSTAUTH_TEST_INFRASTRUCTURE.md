# HostAuth Test Infrastructure — Issue #84

**Status:** Deterministic unit and in-memory HTTP test infrastructure established.
**Milestone:** M0 — Technical Foundation
**Issue:** [#84 — Prepare deterministic unit and HTTP test infrastructure](https://github.com/Kukulcan-Software-Designer/KUKULCAN.SharedKernel.Auth/issues/84)

## 1. Test projects

| Test project | Responsibility | Test framework |
|------------------------------------------------|-------------------------------------------------------------------------|------------------------------------------------------------|
| `KUKULCAN.SharedKernel.HostAuth.Hosting.Tests` | Unit-level tests for reusable HostAuth.Hosting components and contracts | NUnit 5, NUnit3TestAdapter 6.3.1 |
| `KUKULCAN.SharedKernel.HostAuth.Tests` | Host executable and real HTTP-pipeline tests | NUnit 5, NUnit3TestAdapter 6.3.1, WebApplicationFactory 10 |

Both projects use `Microsoft.NET.Test.Sdk 18.11.0`, FluentAssertions 8.x, NUnit.Analyzers 4.15.0 and coverlet.collector 10.1.0. Test projects are non-packable and treat compiler warnings as errors.

## 2. Deterministic time

The test projects provide a `ManualTimeProvider` derived from `TimeProvider`:

- It starts from an explicitly supplied UTC instant.
- It does not read the wall clock for `GetUtcNow()`.
- The Hosting.Tests implementation supports deterministic forward advancement.
- HostAuth.Tests registers its fixed clock in the test host through dependency injection.

Production code is not modified to accommodate tests. Future services that consume `TimeProvider` can receive the controlled test instance.

## 3. In-memory HTTP host

`HostAuthTestWebApplicationFactory` derives from `WebApplicationFactory<Program>` and uses ASP.NET Core `TestServer`.

- The environment is set to `Testing`.
- Configuration sources are cleared and replaced with a minimal in-memory configuration.
- The HTTP pipeline runs in-process; no Kestrel listener or production port is opened.
- Test services replace the tenant and actor contexts through scoped DI registrations.
- The test factory verifies the host can process an HTTP request through the real application pipeline.

The current HostAuth executable intentionally has no application endpoints yet. The pipeline smoke test therefore expects HTTP 404 from the root path; it verifies host startup and request execution, not a future endpoint contract.

## 4. Isolated identity, tenant and signing fixtures

The test-only `HostAuthTestIdentityFixture` uses fixed, non-production GUIDs and an `@hostauth.invalid` email address. It contains no real password or production identity data.

The test host supplies scoped `ITenantContext` and `IAuthActorContext` implementations. Tests verify that each request scope receives independent context instances with the same deterministic fixture identifiers.

`EphemeralSigningMaterial` creates a fresh RSA-2048 key in memory for each test host. The private key is never read from configuration, written to disk, checked into source control or shared with production. The host's DI container disposes the fixture and its RSA key.

## 5. Dependency substitution

The WebApplicationFactory uses `ConfigureTestServices` and removes/replaces the tenant and actor context registrations. It also registers the deterministic `TimeProvider`, identity fixture and ephemeral signing material.

These are test-only substitutions. They do not add production DI registrations or introduce a second identity, tenant-membership or RBAC store. Local authentication remains owned by Auth; the initial flow remains HUMAN-only and federated authentication remains out of scope.

## 6. Coverage collection and report generation

Each production assembly has its own Coverlet runsettings filter:

- `Tests/HostAuth.coverage.runsettings` targets `KUKULCAN.SharedKernel.HostAuth`.
- `Tests/HostAuth.Hosting.coverage.runsettings` targets `KUKULCAN.SharedKernel.HostAuth.Hosting`.

The repository pins ReportGenerator `5.5.11` in `dotnet-tools.json`. Run the complete HostAuth coverage workflow from the repository root:

```bash
bash Tests/scripts/run-hostauth-coverage.sh
```

The script restores the local .NET tool, runs both test projects with `XPlat Code Coverage`, saves each Cobertura report separately, and generates a combined HTML/Cobertura/Markdown report.

Default output directory (ignored by Git):

```text
artifacts/hostauth-coverage/
```

The separate raw Cobertura files preserve assembly attribution even when an assembly currently contains no executable source lines. At this baseline, `KUKULCAN.SharedKernel.HostAuth.Hosting` is an empty production project, so its report correctly contains zero coverable classes/lines. The HostAuth executable has a minimal startup pipeline and its current report covers those startup lines; meaningful business-logic coverage will grow with subsequent implementation issues.

## 7. Standard verification commands

```bash
dotnet test Tests/KUKULCAN.SharedKernel.HostAuth.Hosting.Tests/KUKULCAN.SharedKernel.HostAuth.Hosting.Tests.csproj
dotnet test Tests/KUKULCAN.SharedKernel.HostAuth.Tests/KUKULCAN.SharedKernel.HostAuth.Tests.csproj
bash Tests/scripts/run-hostauth-coverage.sh
```

No production endpoint, authentication flow, JWT implementation, Auth public contract, database object or migration is introduced by this test-infrastructure issue.
