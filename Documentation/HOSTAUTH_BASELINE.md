# HostAuth Technical Baseline — Issue #81

**Captured:** 2026-12-18
**Repository:** KUKULCAN.SharedKernel.Auth
**Branch:** `FEATURES/M0-HostAuth-Technical-Baseline`
**Baseline commit:** `612694029327d2d3a118ddffa0ff69f6d0731a80`
**Milestone:** M0 — Technical Foundation
**Issue:** [#81 — Verify HostAuth solution baseline and scaffold projects](https://github.com/Kukulcan-Software-Designer/KUKULCAN.SharedKernel.Auth/issues/81)

## 1. Purpose and boundaries

This record captures the reproducible starting point before HostAuth functional implementation. It verifies solution membership, project configuration, restore/build health, and the unchanged Auth regression suites.

No HostAuth runtime behavior, public Auth contract, database schema, or migration was added or changed for this baseline record. Existing worktree changes are explicitly classified below and preserved.

## 2. Environment

| Item | Observed value |
|-----------------------|----------------------------------------------------------|
| Machine | `lap01-kukulcan` |
| OS / shell | Linux |
| Selected .NET SDK | `10.0.405` |
| Repository SDK policy | `global.json`: SDK `10.0.0`, `rollForward=latestFeature` |
| Target framework | .NET 10 (`net10.0`) |
| Build configuration | Debug and Release |

## 3. HostAuth solution membership and project configuration

All four HostAuth projects are present in `KUKULCAN.SharedKernel.Auth.slnx`.

| Project | SDK | Target | Nullable | Warnings as errors | ASP.NET Core framework |
|------------------------------------------------------|-------------------------|-----------|----------|--------------------|--------------------------------------------------------|
| `Source/KUKULCAN.SharedKernel.HostAuth.Hosting` | `Microsoft.NET.Sdk` | `net10.0` | enabled | true | Explicit `Microsoft.AspNetCore.App` FrameworkReference |
| `Source/KUKULCAN.SharedKernel.HostAuth` | `Microsoft.NET.Sdk.Web` | `net10.0` | enabled | true | Supplied implicitly by Web SDK |
| `Tests/KUKULCAN.SharedKernel.HostAuth.Hosting.Tests` | `Microsoft.NET.Sdk` | `net10.0` | enabled | true | No explicit FrameworkReference |
| `Tests/KUKULCAN.SharedKernel.HostAuth.Tests` | `Microsoft.NET.Sdk` | `net10.0` | enabled | true | No explicit FrameworkReference |

Additional dependency observations:

- `HostAuth.Hosting` references `KUKULCAN.SharedKernel.Auth` NuGet package version `2.0.0`.
- `HostAuth` references `HostAuth.Hosting` as a project.
- `HostAuth.Tests` references `HostAuth`.
- `HostAuth.Hosting.Tests` references `HostAuth.Hosting`.
- Root `Directory.Build.props` declares package and assembly version `2.0.0`.

The two HostAuth test projects compile successfully, but currently contain no discoverable test cases. Their test discovery commands exit successfully with the test runner reporting that no tests are available. This is scaffold status, not a passing HostAuth behavior suite; implementation tests must be introduced in the relevant later M0 work.

## 4. Restore and build baseline

Commands executed from the repository root:

```bash
dotnet restore KUKULCAN.SharedKernel.Auth.slnx

dotnet build KUKULCAN.SharedKernel.Auth.slnx --configuration Debug --no-restore

dotnet build KUKULCAN.SharedKernel.Auth.slnx --configuration Release --no-restore
```

| Operation | Result | Warnings | Errors | Duration |
|------------------------|---------------------------------|---------:|-------:|---------:|
| Solution restore | passed; all projects up to date | — | — | — |
| Debug solution build | passed | 0 | 0 | 39.96 s |
| Release solution build | passed | 0 | 0 | 17.36 s |

All 13 projects in the solution were included in the Debug and Release build outputs, including all four HostAuth projects.

## 5. Existing Auth regression baseline

The following suites were run sequentially in Release against the real provider test environments. No Auth source, test, or migration files were changed for this run.

Commands:

```bash
dotnet test Tests/KUKULCAN.SharedKernel.Auth.UnitTests/KUKULCAN.SharedKernel.Auth.UnitTests.csproj -c Release --no-build --logger 'console;verbosity=minimal'

dotnet test Tests/KUKULCAN.SharedKernel.Auth.PostgreSQL.Integration/KUKULCAN.SharedKernel.Auth.PostgreSQL.Integration.csproj -c Release --no-build --logger 'console;verbosity=minimal'

dotnet test Tests/KUKULCAN.SharedKernel.Auth.SQLServer.Integration/KUKULCAN.SharedKernel.Auth.SQLServer.Integration.csproj -c Release --no-build --logger 'console;verbosity=minimal'

dotnet test Tests/KUKULCAN.SharedKernel.Auth.MySQL.Integration/KUKULCAN.SharedKernel.Auth.MySQL.Integration.csproj -c Release --no-build --logger 'console;verbosity=minimal'
```

| Suite | Passed | Failed | Skipped |
|------------------------|--------:|-------:|--------:|
| Auth Unit Tests | 80 | 0 | 0 |
| PostgreSQL Integration | 74 | 0 | 0 |
| SQL Server Integration | 67 | 0 | 0 |
| MySQL Integration | 66 | 0 | 0 |
| **Total** | **287** | **0** | **0** |

All four suites passed. The database integration suites ran sequentially to avoid resource contention between provider containers.

## 6. Coverage baseline

The current Auth 2.0.0 coverage evidence is already recorded in [COVERAGE.md](COVERAGE.md), from the 2026-12-18 Release coverage run (287 tests):

| Suite | Line coverage | Branch coverage |
|-----------------------------|--------------:|----------------:|
| Unit tests | 9.0% | 13.7% |
| PostgreSQL Integration | 93.4% | 72.6% |
| SQL Server Integration | 93.5% | 71.8% |
| MySQL Integration | 93.0% | 70.9% |
| Combined Auth line coverage | **96.9%** | Not aggregated |

The security-critical HUMAN context and RBAC method coverage is detailed in `COVERAGE.md`. This issue changes no production code, so no new coverage percentage is claimed and no artificial tests were added merely to change the metric.

## 7. Existing worktree changes — preserved

Before the baseline record was created, the only modified tracked file was the previously requested package-reference update:

```text
Source/KUKULCAN.SharedKernel.HostAuth.Hosting/KUKULCAN.SharedKernel.HostAuth.Hosting.csproj
```

Existing diff:

```diff
- <PackageReference Include="KUKULCAN.SharedKernel.Auth" Version="1.2.0" />
+ <PackageReference Include="KUKULCAN.SharedKernel.Auth" Version="2.0.0" />
```

Classification:

- This is the previously requested Auth package alignment, applied before starting Issue #81.
- It is intentional and must be preserved; it was not discarded or overwritten.
- It is logically associated with dependency-alignment work in M0, not a new functional change made by this baseline verification.
- Restore and both solution builds confirm that package version `2.0.0` resolves and compiles.
- No migration files are modified.

## 8. TDD application for this verification issue

| Stage | Outcome |
|----------|-----------------------------------------------------------------------------------------------------------------------------------------------------|
| TEST | Executed the existing Auth unit and three real-provider regression suites: 287/287 passed. |
| RED | Not applicable: Issue #81 introduces no new runtime behavior or Auth contract. A fabricated failing test would not represent a missing requirement. |
| Source | Added this baseline record only; no production source or test behavior changed. |
| GREEN | Solution restore, Debug build, Release build and all existing Auth regression suites passed. |
| Coverage | Reused the current Auth 2.0.0 coverage evidence documented in `COVERAGE.md`; no production code changed and no new coverage claim was made. |

## 9. Final integrity checks

- `git diff --check`: passed.
- Branch remained `FEATURES/M0-HostAuth-Technical-Baseline`.
- The pre-existing Auth package reference change remained intact.
- No Auth source, test, public contract, or migration file was modified.
- This baseline record does not authorize or perform any Pull Request, merge, package publication, or release.

**Baseline conclusion:** the solution and existing Auth regression baseline are healthy. HostAuth is ready to proceed to the next technical foundation work, with its test projects still requiring meaningful tests before runtime behavior is implemented.

## 10. HostAuth dependency contract — Issue #82

The intended dependency direction is:

```text
KUKULCAN.SharedKernel.HostAuth
  └── ProjectReference → KUKULCAN.SharedKernel.HostAuth.Hosting
        └── PackageReference → KUKULCAN.SharedKernel.Auth (NuGet 2.0.0)
```

The two HostAuth test projects reference their corresponding production projects:

- `HostAuth.Tests` → `HostAuth`
- `HostAuth.Hosting.Tests` → `HostAuth.Hosting`

The Auth dependency remains a NuGet package. A direct `ProjectReference` from `HostAuth.Hosting` to the Auth source project is explicitly not part of the approved architecture. This preserves the published package boundary and ensures the host consumes the same distributable Auth artifact as other KUKULCAN consumers.

Issue #82 therefore verifies the existing dependency graph, rejects stale Auth package versions and reverse/circular HostAuth references, and records the build evidence. It does not require replacing the NuGet reference or introducing runtime behavior.

