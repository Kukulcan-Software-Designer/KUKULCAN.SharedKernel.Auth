# Database Compatibility and Deployment Matrix

**Product:** `KUKULCAN.SharedKernel.Auth`
**Status:** Initial compatibility baseline
**Reviewed:** 2026-12-06
**Runtime target:** `.NET 10` / `net10.0`
**Persistence:** Entity Framework Core 10 with provider-specific migration assemblies

## 1. Purpose and scope

This document defines the database-engine and EF Core provider compatibility baseline for consumers of `KUKULCAN.SharedKernel.Auth`. It is a product compatibility statement, not a certification of any customer's infrastructure.

KUKULCAN does not operate or certify customer production database servers. Each consuming application owner is responsible for identifying its target engine, edition, patch level, topology, security configuration, backup/recovery capability, and deployment permissions, and for checking that the target satisfies this matrix before deployment.

The matrix distinguishes:

- **Provider/engine technical floor:** the minimum stated by the provider documentation or required by schema features used by Auth.
- **KUKULCAN baseline:** the conservative engine release line KUKULCAN is prepared to declare as its initial supported production baseline.
- **Exact test evidence:** the engine build and provider package versions actually used in the migration lifecycle validation.

A provider's general ability to connect to an engine does not, by itself, make that engine version supported by KUKULCAN. A new engine major version, a new provider major version, or a new release track must pass the compatibility gate in section 9 before being declared supported.

## 2. Database engine compatibility matrix

| Engine | Provider/feature technical floor | Initial KUKULCAN production baseline | Exact migration lifecycle test | Status at this revision |
|------------------------|-----------------------------------------------------------------------------------------------------------------------------------------|--------------------------------------|------------------------------------------------------------|----------------------------------------------------------------------------------------------------------------------------------------------------|
| MySQL Community Server | Connector/NET documents MySQL 8.0+. Auth requires enforced `CHECK` constraints; MySQL enforces them from 8.0.16. | MySQL 8.4 LTS | MySQL 8.4.13 Community Server | **Verified on 8.4.13.** The 8.4 LTS line is the initial production baseline; 9.7 LTS and Innovation releases require separate KUKULCAN validation. |
| PostgreSQL | Npgsql EF Core 10 documentation does not set a specific server minimum. The PostgreSQL project currently supports major versions 15–19. | PostgreSQL 16 | PostgreSQL 16.15 | **Verified on 16.15.** PostgreSQL 15, 17, 18 and 19 are not yet part of the KUKULCAN migration lifecycle test evidence. |
| Microsoft SQL Server | Microsoft documents the EF Core SQL Server provider for SQL Server 2019 and later. | SQL Server 2022 | SQL Server 2022 CU14, build 16.0.4135.4, Developer Edition | **Verified on 2022 CU14.** SQL Server 2019 and 2025 require separate KUKULCAN validation. |

### 2.1 Version policy

1. Run a currently supported servicing/patch release of the chosen engine line. Do not interpret the exact tested patch as permission to remain indefinitely on an old patch.
2. The initial KUKULCAN production baseline is deliberately more conservative than some provider-level technical floors. For example, Microsoft's provider documentation lists SQL Server 2019+, but KUKULCAN's initial tested baseline is SQL Server 2022.
3. PostgreSQL 15 is still upstream-supported as of 2026-12-06, but the initial KUKULCAN baseline is PostgreSQL 16 because 16 is the line exercised by the migration lifecycle tests. PostgreSQL 14 reached end of life on 2026-11-12 and is outside the baseline. The current PostgreSQL 16 minor release on the review date is 16.16, while the lifecycle test was executed on 16.15; record and validate the currently supported minor in the release gate rather than treating 16.15 as the latest patch.
4. MySQL 8.0.16 is the schema-feature floor, not the production recommendation. The initial production baseline is the MySQL 8.4 LTS line. Prefer an LTS release track for customer production unless the customer explicitly accepts the shorter upgrade cadence of Innovation releases.
5. Versions newer than the tested baseline are not automatically certified. This applies even when the vendor provider documentation lists them as compatible.
6. Reassess the minimums whenever the .NET/EF Core major version, provider major version, engine support lifecycle, or migration DDL changes.

### 2.2 Development containers observed on `lap01-kukulcan`

The following local containers are development infrastructure only; they are not production servers and are not part of the tested KUKULCAN matrix:

| Local container | Observed engine build | Result |
|-------------------|---------------------------------------------------------|-------------------------------------------------------------------------------------------------------------------------------------------------|
| `mySQL` | MySQL Community Server 26.7.0 | Not tested by the Auth migration lifecycle suite. MySQL 26.7.0 is a calendar-versioned Innovation release; it is not the selected LTS baseline. |
| `myPostgres` | PostgreSQL 18.6 | Not tested by the Auth migration lifecycle suite. |
| `mySQLServer2025` | SQL Server 2025 CU9, 17.0.5015.4, Enterprise Evaluation | Not tested by the Auth migration lifecycle suite. |

Do not use floating image tags such as `latest` as evidence of a stable compatibility target. Pin an explicit engine release and patch for CI and release validation.

## 3. EF Core and provider package matrix

The repository targets `net10.0`. The following package versions were resolved from the migration projects during this review (2026-12-06):

| Component | PostgreSQL | SQL Server | MySQL |
|------------------------------|----------------------------------------------------|-----------------------------------------------------------|-----------------------------------------------|
| EF Core runtime / relational | 10.0.13 | 10.0.13 | 10.0.13 |
| EF Core provider | `Npgsql.EntityFrameworkCore.PostgreSQL` 10.0.3 | `Microsoft.EntityFrameworkCore.SqlServer` 10.0.13 | `MySql.EntityFrameworkCore` 10.0.12 |
| ADO.NET driver | `Npgsql` 10.0.3 | `Microsoft.Data.SqlClient` dependency of provider 10.0.13 | `MySql.Data` 26.10.0 |
| Migration project | `KUKULCAN.SharedKernel.Auth.Migrations.PostgreSQL` | `KUKULCAN.SharedKernel.Auth.Migrations.SQLServer` | `KUKULCAN.SharedKernel.Auth.Migrations.MySQL` |

The project files use `10.*` for the PostgreSQL and SQL Server providers and a fixed `10.0.12` for `MySql.EntityFrameworkCore`. The resolved versions above are the observed restore snapshot, not an instruction to mix arbitrary patch releases.

Package rules:

- Keep EF Core runtime, relational, design-time tooling, and provider packages on the same EF Core **major** version.
- Treat a provider major-version upgrade as a compatibility change requiring the complete provider integration suite and migration lifecycle validation.
- Update and review the ADO.NET driver dependency together with its EF Core provider.
- Keep `dotnet-ef` on major version 10 while the repository targets `net10.0`; the CLI used in the audit was 10.0.15.
- Re-run restore and record the actual resolved versions when changing package constraints. Do not infer the driver version solely from the top-level provider package version.

## 4. Provider-specific schema and configuration requirements

### 4.1 MySQL

The Auth MySQL model relies on:

- InnoDB transactional tables and foreign keys.
- Enforced `CHECK` constraints; the required enforcement behavior starts at MySQL 8.0.16.
- `REGEXP_LIKE` for canonical code validation.
- A stored generated column (`NonRevokedMarker`) and a unique composite index to enforce one non-revoked assignment per user, tenant and role.
- `DATETIME(6)` for UTC timestamps.
- `BEFORE UPDATE` and `BEFORE DELETE` triggers to enforce permanent role-assignment history.
- MySQL database/catalog semantics: the database is the namespace; the provider does not create or rely on a PostgreSQL/SQL Server-style `Auth` schema.

Production configuration must be inspected, not assumed. Record at least `VERSION()`, `version_comment`, `log_bin`, `binlog_format`, `log_bin_trust_function_creators`, `sql_mode`, `lower_case_table_names`, `default_storage_engine`, `character_set_server`, `collation_server`, and the database collation.

Use InnoDB. The application and migration behavior must not depend on a case-insensitive table-name setting; the validated MySQL 8.4 environment used `lower_case_table_names=0`.

### 4.2 PostgreSQL

- Auth objects are placed in the `Auth` schema after the provider's schema-move migration.
- The deployment principal must be able to create and manage that schema and the objects in the provider-specific migration script.
- Record server version, database encoding, locale/collation, timezone, WAL/replication configuration where applicable, and database connection/transaction settings.
- Do not interpret a successful MySQL migration as evidence that PostgreSQL schema creation, schema ownership, or rollback permissions are correct.

### 4.3 SQL Server

- Auth objects are placed in the `Auth` schema; `__EFMigrationsHistory` is maintained by EF Core in the configured default history schema.
- Record exact product version/build, edition, database compatibility level, collation, recovery model, database state, and relevant server/database options.
- The deployment principal must be able to create/manage the `Auth` schema and all tables, indexes, constraints and triggers in the provider-specific migration script.
- Do not infer SQL Server 2025 compatibility from a successful SQL Server 2022 run.

## 5. Migration and runtime identities

### 5.1 Separate deployment and runtime identities

The consuming application should use separate identities for schema deployment and normal application access.

- **Migration identity:** used by the controlled deployment step and granted only the privileges required by the exact forward migration set.
- **MySQL trigger DEFINER identity:** in the current MySQL migrations, the account that executes `CREATE TRIGGER` becomes the `DEFINER` because the migration does not specify one explicitly. The verified setup uses the stable `auth_migrator` account for both migration creation and trigger execution. It is not an application login and must remain present while the triggers reference it.
- **Runtime identity:** used by the running application. It must not be a schema owner, database administrator, or migration identity. It must not be able to create/alter/drop schema objects or create triggers.
- **Rollback/recovery identity:** a controlled operator/DBA identity with the elevated privileges required for the exact `Down` operation or restore procedure. Do not assume the forward-migration grant is sufficient for rollback.

The exact least-privilege grants for PostgreSQL and SQL Server have not yet been certified. Their deployment administrators must review the provider SQL and schema ownership model rather than reusing MySQL grants.

### 5.2 MySQL least-privilege evidence

The following schema-scoped grants were tested successfully for forward migration (`Up`) on MySQL 8.4.13 with binary logging enabled:

```sql
GRANT CREATE, ALTER, INDEX, REFERENCES, SELECT, INSERT, TRIGGER
ON `<auth_database>`.* TO '<auth_migrator>'@'<host_pattern>';
```

The tested runtime grant was:

```sql
GRANT SELECT, INSERT, UPDATE, DELETE
ON `<auth_database>`.* TO '<auth_runtime>'@'<host_pattern>';
```

The runtime account successfully performed normal DML; the Auth triggers rejected invalid history updates and physical deletes. The runtime account did not have `TRIGGER`, `CREATE`, `ALTER`, `DROP`, `SUPER`, or global administrative privileges.

**Important limitation:** the MySQL least-privilege test covered forward migration and runtime DML. The `database update 0` rollback test was executed with an administrative account, not with the least-privilege `auth_migrator` grant shown above. The tested grant does not include `DROP`. Therefore, do not claim that this grant can execute `Down`. A rollback role must be granted the additional object-drop/trigger permissions needed by the reviewed `Down` SQL, and that role must be validated separately before being used in production.

## 6. MySQL triggers, DEFINER and binary logging

### 6.1 Stable DEFINER identity

The Auth migration creates triggers without an explicit `DEFINER` clause. MySQL therefore assigns the identity that executes `CREATE TRIGGER` as the trigger definer.

Required operational rules:

1. Create a stable account such as `auth_migrator@<host_pattern>` before applying the migration.
2. Run trigger creation using that identity so `INFORMATION_SCHEMA.TRIGGERS.DEFINER` resolves to the intended account.
3. MySQL checks trigger activation in the definer security context. For this trigger body, the documented checks include `TRIGGER` and `SELECT` on the subject table because it references `OLD`/`NEW`. The current verified migration identity also has schema-scoped DDL/data grants required by `Up`; do not claim those broader grants are the minimum runtime privileges of the trigger itself.
4. Do not use `root` or another general DBA identity as the persistent trigger definer. Do not use the definer as the application runtime login.
5. The migration account may be locked for direct login after deployment if the operational process supports it; account locking and password rotation were tested without changing the stored `DEFINER`. The account must nevertheless continue to exist.
6. Do not drop or rename the definer account while Auth triggers reference it.
7. After deployment, query `INFORMATION_SCHEMA.TRIGGERS` and verify the exact `DEFINER` value for both `TR_RoleAssignments_ProtectUpdate` and `TR_RoleAssignments_ProtectDelete`.

### 6.2 Binary logging

The tested MySQL 8.4.13 configuration used:

- `log_bin=ON`;
- `binlog_format=ROW`;
- trigger creation during the controlled migration step;
- trigger execution after the trust setting was restored to `OFF`.

`CREATE TRIGGER` requires the table-level `TRIGGER` privilege. With binary logging enabled, MySQL documents that trigger creation can also be subject to the binary-logging restrictions and may require `SUPER`. The `log_bin_trust_function_creators` variable applies to trigger creation as well as stored-function creation.

`log_bin_trust_function_creators` is dynamic and deprecated in the MySQL 8.4 and 26.7 manuals. It must not be treated as a permanent product prerequisite or assumed to exist unchanged in future server releases.

### 6.3 Temporary trust-setting procedure

When the target MySQL release requires the trust setting for this migration and the variable remains available:

1. A DBA/deployment operator with the required global system-variable privilege reads and records the current global value.
2. The migration is scheduled in a controlled deployment window.
3. The operator temporarily sets `GLOBAL log_bin_trust_function_creators=ON`.
4. The migration identity applies the reviewed Auth migration set. Do not grant `SUPER` or `SYSTEM_VARIABLES_ADMIN` to the application runtime identity or ordinary application credentials.
5. A guaranteed cleanup path restores the recorded original value on success and on ordinary process failure (for example, shell `trap` cleanup).
6. The operator independently queries the global variable and verifies it exactly matches the recorded value before closing the deployment.
7. Verify the triggers, their `DEFINER`, and DML enforcement after the setting is restored.

This mechanism is temporary and deprecated. If a target server version removes or changes it, stop and validate the alternative supported procedure for that exact server release; do not bypass the restriction by granting permanent global administrator privileges to the migration account.

## 7. Deployment procedure for consuming applications

Production schema changes must be an explicit deployment/database step, not an implicit migration at every application startup.

### 7.1 Pre-deployment

1. Identify the exact provider, engine version/build, edition, patch, database/instance, cluster/replication topology, collation, timezone, and relevant engine configuration.
2. Confirm that the target satisfies the KUKULCAN compatibility baseline and is still within its vendor support lifecycle.
3. Identify the exact provider migration assembly and the exact application release that consumes the resulting schema.
4. Build the migration artifacts from the approved source revision. Do not edit an already-applied migration.
5. Generate and review the provider-specific SQL for the target migration range. Confirm the `Up` SQL and the data transformations/backfills.
6. Rehearse on a staging database restored from a representative backup or production-like copy, using the same engine release line and configuration.
7. Create a database backup or verified point-in-time recovery point according to the customer's policy. Verify that restoration is operationally possible.
8. Confirm the migration identity, runtime identity and rollback/recovery identity separately. Store credentials in a secret manager or protected deployment environment, never in source control or logs.
9. Agree a maintenance/compatibility window and ensure the old/new application versions will not issue incompatible queries during the schema transition.

### 7.2 Apply forward migrations

Set only the canonical environment variables:

- `KUKULCAN__DATABASE__PROVIDER`: `PostgresSql`, `SqlServer`, or `MySql`;
- `KUKULCAN__DATABASE__CONNECTIONSTRING`: secret connection string for the selected target.

Use the matching project:

```bash
# PostgreSQL
dotnet ef database update \
   --project Source/KUKULCAN.SharedKernel.Auth.Migrations.PostgreSQL/KUKULCAN.SharedKernel.Auth.Migrations.PostgreSQL.csproj

# SQL Server
dotnet ef database update \
   --project Source/KUKULCAN.SharedKernel.Auth.Migrations.SQLServer/KUKULCAN.SharedKernel.Auth.Migrations.SQLServer.csproj

# MySQL
dotnet ef database update \
   --project Source/KUKULCAN.SharedKernel.Auth.Migrations.MySQL/KUKULCAN.SharedKernel.Auth.Migrations.MySQL.csproj
```

Run the command from the repository root with the matching environment variables set in the protected deployment process. The provider value must match the migration project. Do not put credentials in command history, scripts committed to the repository, CI output, or diagnostic logs.

After applying migrations:

- verify `__EFMigrationsHistory` contains the expected complete migration sequence and no unexpected pending migrations;
- verify the provider-specific `Auth` schema/database objects, indexes, constraints, foreign keys, triggers and functions;
- for MySQL, verify both trigger definitions and their `DEFINER` before the application starts using the schema;
- verify seed data and historical-user backfill where applicable;
- run a provider-specific Auth connectivity and persistence smoke test;
- deploy/enable the application version that expects the new schema, then monitor application and database health.

### 7.3 Rollback and recovery

A successful `Down` migration is not equivalent to a data-safe production rollback.

- The Auth RBAC `Down` migration drops the RBAC tables and associated trigger/function objects. The initial migration `Down` also removes the Auth user and tenant-membership tables. Data stored in those objects is lost if those migrations are reverted.
- The three-engine rollback test in this repository was performed only on disposable databases with external sentinel tables. It proves the migration `Down` scripts remove their own objects and preserve unrelated objects; it does not prove that customer data can be recovered after `Down`.
- Do not use `dotnet ef database update 0` as a routine production application rollback.
- For a failed application release, prefer a backward-compatible application rollback while retaining the expanded schema, or deploy a forward corrective migration.
- If an actual database schema rollback is unavoidable, first verify the target previous migration, inspect the exact provider `Down` SQL and its data-loss effects, obtain an approved backup/PITR recovery point, use a dedicated elevated rollback operator, and rehearse the exact operation on a restored production-like copy.
- If migration execution fails partway, do not blindly rerun it. Compare the migration history with actual schema objects and data, capture the failure evidence, then use a reviewed repair migration or restore procedure.

A deployment runbook must record the migration IDs before and after the operation, application build, engine build, provider package versions, operator identity, backup/recovery reference, validation results and any deviations.

## 8. Responsibility of the consuming application owner

The consumer is responsible for:

- selecting and operating a vendor-supported database release and licensed edition;
- ensuring the engine, provider package, .NET runtime and EF Core major versions satisfy this matrix;
- supplying correct TLS, network, collation, timezone, storage, replication, backup and recovery configuration;
- creating and protecting migration, runtime, and rollback identities;
- following the MySQL DEFINER and binary-logging procedure where MySQL is selected;
- reviewing provider-specific SQL and all data-loss implications of `Down` migrations;
- testing the exact target engine patch and edition in staging before production deployment;
- maintaining backups, monitoring, recovery procedures and operational evidence;
- requesting/performing a new compatibility validation when the target is outside the currently verified matrix.

KUKULCAN's matrix describes tested product compatibility. It does not certify the customer's server configuration, security posture, availability, backup quality, licensing, or operational readiness.

## 9. Compatibility release gate

A new engine release line or provider package version may be promoted to the KUKULCAN supported matrix only after the following evidence is recorded for that exact provider/engine combination:

1. Restore/build using the intended .NET and EF Core package set.
2. Apply all migrations from an empty supported database.
3. Upgrade from the previous supported migration state, including required data backfills.
4. Validate tables, indexes, unique constraints, foreign keys, CHECK constraints, generated/filtered indexes and provider-specific schema placement.
5. Validate Auth persistence, tenant isolation, RBAC resolution and role-assignment history/invariants.
6. Validate triggers/functions and runtime enforcement under the intended runtime identity.
7. Validate forward migration with the intended least-privilege migration identity.
8. Validate rollback on a disposable/restore-copy database, verify absence of Auth-owned residuals, and verify unrelated sentinel objects/data remain.
9. Reapply migrations after rollback and verify the final schema/history.
10. Record the exact server build, edition, compatibility level, OS/container image digest, EF Core/provider/driver versions, relevant server settings, test results and unresolved limitations.

For MySQL, the gate additionally records binary logging state/format, the trust variable, migration creator identity, resulting trigger `DEFINER`, runtime grants, and restoration of the original trust-variable value.

## 10. Current evidence summary

| Evidence | MySQL 8.4.13 | PostgreSQL 16.15 | SQL Server 2022 CU14 |
|------------------------------------------------------------|-------------:|------------------:|---------------------:|
| Full forward migration | Pass | Pass | Pass |
| Full `database update 0` on disposable database | Pass | Pass | Pass |
| Auth objects removed after rollback | Pass | Pass | Pass |
| External sentinel object/data preserved | Pass | Pass | Pass |
| Full forward re-application after rollback | Pass | Pass | Pass |
| Forward migration using least-privilege migration identity | Pass | Not yet certified | Not yet certified |
| Rollback using least-privilege migration identity | Not tested | Not tested | Not tested |

MySQL 8.4.13 also passed a separate least-privilege `Up` test with a stable `auth_migrator@%` trigger definer, runtime DML enforcement, account lock/password rotation checks, and temporary trust-variable restoration. The least-privilege `Down` path remains untested.

The SQL Server lifecycle test used Developer Edition. It does not certify every licensed SQL Server edition or every customer's database compatibility level.

## 11. Authoritative references

### Repository contracts

- [Migration and deployment guidance](MIGRATIONS.md)
- [Configuration contract](CONFIGURATION.md)
- Provider-specific migration projects under `Source/KUKULCAN.SharedKernel.Auth.Migrations.*`.

### Microsoft / EF Core

- [EF Core database providers and provider compatibility guidance](https://learn.microsoft.com/en-us/ef/core/providers/)
- [EF Core SQL Server provider: supported engines](https://learn.microsoft.com/en-us/ef/core/providers/sql-server/)
- [SQL Server 2022 lifecycle](https://learn.microsoft.com/en-us/lifecycle/products/sql-server-2022)
- [SQL Server 2025 lifecycle](https://learn.microsoft.com/en-us/lifecycle/products/sql-server-2025)

### PostgreSQL / Npgsql

- [Npgsql EF Core 10 release notes](https://www.npgsql.org/efcore/release-notes/10.0.html)
- [PostgreSQL versioning and support policy, including current minor releases](https://www.postgresql.org/support/versioning/)

### MySQL / Connector/NET

- [Connector/NET EF Core support and MySQL server requirements](https://dev.mysql.com/doc/connector-net/en/connector-net-entityframework-core.html)
- [MySQL 8.0 CHECK constraint enforcement](https://dev.mysql.com/doc/refman/8.0/en/create-table-check-constraints.html)
- [MySQL 26.7.0 Innovation release identification](https://dev.mysql.com/doc/refman/26.7/en/preface.html)
- [MySQL LTS and Innovation release model](https://dev.mysql.com/doc/refman/8.4/en/mysql-releases.html)
- [MySQL 8.4 trigger creation, DEFINER and activation privileges](https://dev.mysql.com/doc/refman/8.4/en/create-trigger.html)
- [MySQL 8.4 binary-logging system variables, including `log_bin_trust_function_creators`](https://dev.mysql.com/doc/refman/8.4/en/replication-options-binary-log.html)
- [MySQL 8.4 stored-object DEFINER security](https://dev.mysql.com/doc/refman/8.4/en/stored-objects-security.html)

---

This matrix must be reviewed when a provider or engine support lifecycle changes, when Auth migrations introduce new engine-specific features, and before KUKULCAN declares a new engine major version supported.
