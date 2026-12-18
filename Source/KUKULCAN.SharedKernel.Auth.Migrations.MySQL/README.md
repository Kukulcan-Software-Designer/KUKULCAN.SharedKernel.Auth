# KUKULCAN.SharedKernel.Auth.Migrations.MySQL 2.0.0

This package contains the Entity Framework Core 10 migration assembly for **KUKULCAN.SharedKernel.Auth 2.0.0** on MySQL. It does not contain the Auth domain or application services; install the matching `KUKULCAN.SharedKernel.Auth` package as well.

## Compatibility

- Target framework: .NET 10 (`net10.0`).
- Auth package: `KUKULCAN.SharedKernel.Auth` 2.0.0.
- EF Core provider: `MySql.EntityFrameworkCore 10.0.12`.
- Validated database baseline: MySQL 8.4.13 Community Server.
- Schema behavior: MySQL uses the selected database as its schema; there is no separate `Auth` schema.

## Migration configuration

Configure `KukulcanDatabaseOptions.Provider` as `MySql` and use this assembly as the EF Core migrations assembly:

```csharp
options.UseMySQL(connectionString, database =>
    database.MigrationsAssembly("KUKULCAN.SharedKernel.Auth.Migrations.MySQL"));
```

Apply migrations through the consuming application's controlled deployment process. Do not grant schema-alteration privileges to the normal application runtime account unless the deployment model explicitly requires it.

## Upgrade guidance

Deploy this migration package together with the matching `KUKULCAN.SharedKernel.Auth` version. Apply migrations through a controlled deployment process and verify the resulting schema and application behavior before enabling the upgraded service.
