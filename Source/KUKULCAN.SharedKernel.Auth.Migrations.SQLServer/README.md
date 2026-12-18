# KUKULCAN.SharedKernel.Auth.Migrations.SQLServer 2.0.0

This package contains the Entity Framework Core 10 migration assembly for **KUKULCAN.SharedKernel.Auth 2.0.0** on SQL Server. It does not contain the Auth domain or application services; install the matching `KUKULCAN.SharedKernel.Auth` package as well.

## Compatibility

- Target framework: .NET 10 (`net10.0`).
- Auth package: `KUKULCAN.SharedKernel.Auth` 2.0.0.
- EF Core provider: `Microsoft.EntityFrameworkCore.SqlServer 10.0.16`.
- Validated database baseline: Microsoft SQL Server 2022 CU14.
- Auth schema: `Auth` for this database provider.

## Migration configuration

Configure `KukulcanDatabaseOptions.Provider` as `SqlServer` and use this assembly as the EF Core migrations assembly:

```csharp
options.UseSqlServer(connectionString, database =>
    database.MigrationsAssembly("KUKULCAN.SharedKernel.Auth.Migrations.SQLServer"));
```

Apply migrations through the consuming application's controlled deployment process. Do not grant schema-alteration privileges to the normal application runtime account unless the deployment model explicitly requires it.

## Upgrade guidance

Deploy this migration package together with the matching `KUKULCAN.SharedKernel.Auth` version. Apply migrations through a controlled deployment process and verify the resulting schema and application behavior before enabling the upgraded service.
