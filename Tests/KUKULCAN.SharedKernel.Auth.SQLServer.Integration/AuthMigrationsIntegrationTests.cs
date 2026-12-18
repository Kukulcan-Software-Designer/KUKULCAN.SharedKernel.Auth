using System.Data.Common;
using KUKULCAN.SharedKernel.Abstractions;
using KUKULCAN.SharedKernel.Auth.Persistence;
using KUKULCAN.SharedKernel.Database.Abstractions;
using KUKULCAN.SharedKernel.Database.Configuration;
using KUKULCAN.SharedKernel.DomainEvents.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Moq;
using NUnit.Framework;

namespace KUKULCAN.SharedKernel.Auth.SQLServer.Integration;

[TestFixture]
[NonParallelizable]
public sealed class AuthMigrationsIntegrationTests
{
    [Test]
    public async Task Migrations_CanBeAppliedToSqlServerDatabase()
    {
        var connectionString = CreateUniqueDatabaseConnectionString(
            SqlServerAuthenticationDatabase.ConnectionString);

        await using var context = new AuthDbContext(
            Options.Create(new KukulcanDatabaseOptions
            {
                Provider = DatabaseProvider.SqlServer,
                ConnectionString = connectionString
            }),
            new TestTenantContext(Guid.NewGuid()),
            new Mock<IClock>(MockBehavior.Strict).Object,
            new Mock<IDomainEventDispatcher>(MockBehavior.Strict).Object);

        await context.Database.MigrateAsync();

        Assert.That(await context.Database.GetPendingMigrationsAsync(), Is.Empty);
        var connection = context.Database.GetDbConnection();
        await connection.OpenAsync();
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT COUNT(*)
                FROM INFORMATION_SCHEMA.TABLES
                WHERE TABLE_SCHEMA = 'Auth'
                  AND TABLE_NAME IN ('FederatedIdentities', 'FederatedIdentityLinks');
                """;
            Assert.That(Convert.ToInt32(await command.ExecuteScalarAsync()), Is.Zero);

            command.CommandText = """
                SELECT COUNT(*)
                FROM INFORMATION_SCHEMA.COLUMNS
                WHERE TABLE_SCHEMA = 'Auth'
                  AND TABLE_NAME = 'IdentityAuditEvents'
                  AND COLUMN_NAME = 'Provider';
                """;
            Assert.That(Convert.ToInt32(await command.ExecuteScalarAsync()), Is.Zero);
        }
        Assert.That(await context.Database.CanConnectAsync(), Is.True);
        Assert.That(await context.Users.AnyAsync(), Is.False);
        Assert.That(await context.TenantMemberships.AnyAsync(), Is.False);
        Assert.That(await context.IdentityAuditEvents.AnyAsync(), Is.False);
        Assert.That(await context.Modules.CountAsync(), Is.EqualTo(1));
        Assert.That(await context.Modules.Select(module => module.Code).SingleAsync(), Is.EqualTo("AUTH"));
        Assert.That(await context.Permissions.CountAsync(), Is.EqualTo(8));
        Assert.That(await context.BusinessRoles.CountAsync(), Is.EqualTo(1));
        Assert.That(await context.BusinessRoles.Select(role => role.Code).SingleAsync(), Is.EqualTo("AUTH.ADMIN"));
        Assert.That(await context.BusinessRolePermissions.CountAsync(), Is.EqualTo(6));
        Assert.That(await context.RoleAssignments.AnyAsync(), Is.False);
        Assert.That(await context.Actors.CountAsync(), Is.EqualTo(1));
        Assert.That(await context.Actors.Select(actor => actor.Code).SingleAsync(), Is.EqualTo("AUTH.SYSTEM"));
    }

    [Test]
    public async Task Migrations_CreateAuthTablesInAuthSchema()
    {
        var connectionString = CreateUniqueDatabaseConnectionString(
            SqlServerAuthenticationDatabase.ConnectionString);

        await using var context = new AuthDbContext(
            Options.Create(new KukulcanDatabaseOptions
            {
                Provider = DatabaseProvider.SqlServer,
                ConnectionString = connectionString
            }),
            new TestTenantContext(Guid.NewGuid()),
            new Mock<IClock>(MockBehavior.Strict).Object,
            new Mock<IDomainEventDispatcher>(MockBehavior.Strict).Object);

        await context.Database.MigrateAsync();

        await using var connection = context.Database.GetDbConnection();
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT COUNT(*)
            FROM INFORMATION_SCHEMA.TABLES
            WHERE TABLE_SCHEMA = 'Auth'
              AND TABLE_NAME IN ('Users', 'TenantMemberships', 'Actors', 'Modules', 'Permissions', 'BusinessRoles', 'BusinessRolePermissions', 'RoleAssignments');
            """;

        var count = Convert.ToInt32(await command.ExecuteScalarAsync());

        Assert.That(count, Is.EqualTo(8));
    }

    private static string CreateUniqueDatabaseConnectionString(string connectionString)
    {
        var builder = new DbConnectionStringBuilder
        {
            ConnectionString = connectionString
        };

        builder["Initial Catalog"] = $"AuthMigration_{Guid.NewGuid():N}";
        return builder.ConnectionString;
    }

    private sealed class TestTenantContext(Guid tenantId) : ITenantContext
    {
        public Guid TenantId { get; } = tenantId;
    }
}
