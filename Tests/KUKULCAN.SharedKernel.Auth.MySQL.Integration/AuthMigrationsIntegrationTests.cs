using KUKULCAN.SharedKernel.Abstractions;
using KUKULCAN.SharedKernel.Auth.Persistence;
using KUKULCAN.SharedKernel.Database.Abstractions;
using KUKULCAN.SharedKernel.Database.Configuration;
using KUKULCAN.SharedKernel.DomainEvents.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Moq;
using NUnit.Framework;

namespace KUKULCAN.SharedKernel.Auth.MySQL.Integration;

[TestFixture]
[NonParallelizable]
public sealed class AuthMigrationsIntegrationTests
{
    [Test]
    public async Task Migrations_CanBeAppliedToMySqlDatabase()
    {
        await using var context = new AuthDbContext(
            Options.Create(new KukulcanDatabaseOptions
            {
                Provider = DatabaseProvider.MySql,
                ConnectionString = MySQLAuthenticationDatabase.ConnectionString
            }),
            new TestTenantContext(Guid.NewGuid()),
            new Mock<IClock>(MockBehavior.Strict).Object,
            new Mock<IDomainEventDispatcher>(MockBehavior.Strict).Object);

        await context.Database.ExecuteSqlRawAsync("DROP TRIGGER IF EXISTS TR_RoleAssignments_ProtectUpdate");
        await context.Database.ExecuteSqlRawAsync("DROP TRIGGER IF EXISTS TR_RoleAssignments_ProtectDelete");
        await context.Database.ExecuteSqlRawAsync("DROP TABLE IF EXISTS BusinessRolePermissions");
        await context.Database.ExecuteSqlRawAsync("DROP TABLE IF EXISTS RoleAssignments");
        await context.Database.ExecuteSqlRawAsync("DROP TABLE IF EXISTS Permissions");
        await context.Database.ExecuteSqlRawAsync("DROP TABLE IF EXISTS BusinessRoles");
        await context.Database.ExecuteSqlRawAsync("DROP TABLE IF EXISTS Actors");
        await context.Database.ExecuteSqlRawAsync("DROP TABLE IF EXISTS Modules");
        await context.Database.ExecuteSqlRawAsync("DROP TABLE IF EXISTS FederatedIdentityLinks");
        await context.Database.ExecuteSqlRawAsync("DROP TABLE IF EXISTS FederatedIdentities");
        await context.Database.ExecuteSqlRawAsync("DROP TABLE IF EXISTS TenantMemberships");
        await context.Database.ExecuteSqlRawAsync("DROP TABLE IF EXISTS Users");
        await context.Database.ExecuteSqlRawAsync("DROP TABLE IF EXISTS IdentityAuditEvents");
        await context.Database.ExecuteSqlRawAsync("DROP TABLE IF EXISTS __EFMigrationsHistory");

        await context.Database.MigrateAsync();

        Assert.That(await context.Database.GetPendingMigrationsAsync(), Is.Empty);
        Assert.That(await context.Database.CanConnectAsync(), Is.True);
        Assert.That(await context.Users.AnyAsync(), Is.False);
        Assert.That(await context.TenantMemberships.AnyAsync(), Is.False);
        Assert.That(await context.IdentityAuditEvents.AnyAsync(), Is.False);
        var connection = context.Database.GetDbConnection();
        await connection.OpenAsync();
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT COUNT(*) FROM information_schema.tables WHERE table_schema = DATABASE() AND table_name IN ('FederatedIdentities', 'FederatedIdentityLinks')";
            Assert.That(Convert.ToInt32(await command.ExecuteScalarAsync()), Is.Zero);

            command.CommandText = "SELECT COUNT(*) FROM information_schema.columns WHERE table_schema = DATABASE() AND table_name = 'IdentityAuditEvents' AND column_name = 'Provider'";
            Assert.That(Convert.ToInt32(await command.ExecuteScalarAsync()), Is.Zero);
        }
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

    private sealed class TestTenantContext(Guid tenantId) : ITenantContext
    {
        public Guid TenantId { get; } = tenantId;
    }
}
