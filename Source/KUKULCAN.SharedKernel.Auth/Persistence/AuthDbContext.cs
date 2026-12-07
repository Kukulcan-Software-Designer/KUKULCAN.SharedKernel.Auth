using KUKULCAN.SharedKernel.Abstractions;
using KUKULCAN.SharedKernel.Auth.Authorization;
using KUKULCAN.SharedKernel.Auth.Entities;
using KUKULCAN.SharedKernel.Database;
using KUKULCAN.SharedKernel.Database.Abstractions;
using KUKULCAN.SharedKernel.Database.Configuration;
using KUKULCAN.SharedKernel.Database.Interceptors;
using KUKULCAN.SharedKernel.DomainEvents.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Options;

namespace KUKULCAN.SharedKernel.Auth.Persistence;

/// <summary>Database context for authentication and authorization persistence.</summary>
public sealed class AuthDbContext : KukulcanDbContextBase
{
    private readonly KukulcanDatabaseOptions _databaseOptions;

    /// <summary>Initializes the authentication database context.</summary>
    public AuthDbContext(
        IOptions<KukulcanDatabaseOptions> options,
        ITenantContext tenantContext,
        IClock clock,
        IDomainEventDispatcher domainEventDispatcher,
        SlowQueryInterceptor? slowQueryInterceptor = null)
        : base(options, tenantContext, clock, domainEventDispatcher, slowQueryInterceptor)
    {
        _databaseOptions = options.Value;
    }

    /// <summary>Gets the persisted local users.</summary>
    public DbSet<AuthUserEntity> Users => Set<AuthUserEntity>();
    /// <summary>Gets the persisted tenant memberships for local users.</summary>
    public DbSet<AuthTenantMembershipEntity> TenantMemberships => Set<AuthTenantMembershipEntity>();
    /// <summary>Gets the persisted federated identities.</summary>
    public DbSet<AuthFederatedIdentityEntity> FederatedIdentities => Set<AuthFederatedIdentityEntity>();
    /// <summary>Gets the shared functional modules.</summary>
    public DbSet<AuthModuleEntity> Modules => Set<AuthModuleEntity>();
    /// <summary>Gets the atomic permissions.</summary>
    public DbSet<AuthPermissionEntity> Permissions => Set<AuthPermissionEntity>();
    /// <summary>Gets the shared business roles.</summary>
    public DbSet<AuthBusinessRoleEntity> BusinessRoles => Set<AuthBusinessRoleEntity>();
    /// <summary>Gets the role-permission relationships.</summary>
    public DbSet<AuthBusinessRolePermissionEntity> BusinessRolePermissions => Set<AuthBusinessRolePermissionEntity>();
    /// <summary>Gets the tenant-scoped role assignment history.</summary>
    public DbSet<AuthRoleAssignmentEntity> RoleAssignments => Set<AuthRoleAssignmentEntity>();
    /// <summary>Gets the human, service, and system audit actors.</summary>
    public DbSet<AuthActorEntity> Actors => Set<AuthActorEntity>();
    /// <summary>Gets immutable identity operation and security audit events.</summary>
    public DbSet<AuthIdentityAuditEventEntity> IdentityAuditEvents => Set<AuthIdentityAuditEventEntity>();

    /// <inheritdoc />
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        base.OnConfiguring(optionsBuilder);

        var relationalOptions = RelationalOptionsExtension.Extract(optionsBuilder.Options);

        ((IDbContextOptionsBuilderInfrastructure)optionsBuilder)
            .AddOrUpdateExtension(
                relationalOptions.WithMigrationsAssembly(
                    AuthMigrations.GetAssemblyName(_databaseOptions.Provider)));
    }

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        if (_databaseOptions.Provider != DatabaseProvider.MySql)
        {
            modelBuilder.HasDefaultSchema("Auth");
        }

        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfiguration(new AuthIdentityAuditEventEntityConfiguration());

        ConfigureProviderSpecificIndexes(modelBuilder);

        if (_databaseOptions.Provider == DatabaseProvider.SqlServer)
        {
            modelBuilder.Entity<AuthRoleAssignmentEntity>()
                .ToTable("RoleAssignments", table =>
                    table.HasTrigger("TR_RoleAssignments_ProtectHistory"));
        }
    }

    /// <inheritdoc />
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        NormalizeCatalogCodes();
        EnsureHumanActors();
        EnsureIdentityAuditEventsAreAppendOnly();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    /// <inheritdoc />
    public override int SaveChanges()
        => SaveChanges(acceptAllChangesOnSuccess: true);

    /// <inheritdoc />
    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        NormalizeCatalogCodes();
        EnsureHumanActors();
        EnsureIdentityAuditEventsAreAppendOnly();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    /// <inheritdoc />
    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        => SaveChangesAsync(acceptAllChangesOnSuccess: true, cancellationToken);


    private void EnsureIdentityAuditEventsAreAppendOnly()
    {
        if (ChangeTracker.Entries<AuthIdentityAuditEventEntity>()
            .Any(entry => entry.State is EntityState.Modified or EntityState.Deleted))
        {
            throw new InvalidOperationException("Identity audit events are append-only and cannot be modified or deleted.");
        }
    }

    private void NormalizeCatalogCodes()
    {
        foreach (var entry in ChangeTracker.Entries<AuthModuleEntity>()
                     .Where(entry => entry.State is EntityState.Added or EntityState.Modified))
        {
            entry.Entity.Code = AuthCodeNormalizer.Normalize(entry.Entity.Code);
        }

        foreach (var entry in ChangeTracker.Entries<AuthPermissionEntity>()
                     .Where(entry => entry.State is EntityState.Added or EntityState.Modified))
        {
            entry.Entity.Code = AuthCodeNormalizer.Normalize(entry.Entity.Code);
        }

        foreach (var entry in ChangeTracker.Entries<AuthBusinessRoleEntity>()
                     .Where(entry => entry.State is EntityState.Added or EntityState.Modified))
        {
            entry.Entity.Code = AuthCodeNormalizer.Normalize(entry.Entity.Code);
        }

        foreach (var entry in ChangeTracker.Entries<AuthUserEntity>()
                     .Where(entry => entry.State is EntityState.Added or EntityState.Modified))
        {
            entry.Entity.Email = entry.Entity.Email.Trim().ToLowerInvariant();
        }
    }

    private void EnsureHumanActors()
    {
        foreach (var entry in ChangeTracker.Entries<AuthUserEntity>()
                     .Where(entry => entry.State == EntityState.Added))
        {
            var user = entry.Entity;
            user.Actor ??= new AuthActorEntity
            {
                ActorId = user.UserId,
                ActorType = AuthActorType.Human,
                UserId = user.UserId,
                Code = $"HUMAN_{user.UserId:N}",
                Name = user.Email,
                IsActive = true
            };
        }
    }

    private void ConfigureProviderSpecificIndexes(ModelBuilder modelBuilder)
    {
        var assignment = modelBuilder.Entity<AuthRoleAssignmentEntity>();

        if (_databaseOptions.Provider == DatabaseProvider.MySql)
        {
            assignment.Property(entity => entity.AssignedAtUtc).HasColumnType("datetime(6)");
            assignment.Property(entity => entity.ExpiresAtUtc).HasColumnType("datetime(6)");
            assignment.Property(entity => entity.RevokedAtUtc).HasColumnType("datetime(6)");

            assignment.Property(entity => entity.NonRevokedMarker)
                .HasComputedColumnSql(
                    "CASE WHEN RevokedAtUtc IS NULL THEN 1 ELSE NULL END",
                    stored: true);

            assignment.HasIndex(entity => new
                {
                    entity.UserId,
                    entity.TenantId,
                    entity.RoleId,
                    entity.NonRevokedMarker
                })
                .IsUnique()
                .HasDatabaseName("UX_AuthRoleAssignments_NonRevoked");
        }
        else
        {
            assignment.Ignore(entity => entity.NonRevokedMarker);

            var assignmentFilter = _databaseOptions.Provider == DatabaseProvider.PostgresSql
                ? "\"RevokedAtUtc\" IS NULL"
                : "[RevokedAtUtc] IS NULL";

            assignment.HasIndex(entity => new
                {
                    entity.UserId,
                    entity.TenantId,
                    entity.RoleId
                })
                .IsUnique()
                .HasFilter(assignmentFilter)
                .HasDatabaseName("UX_AuthRoleAssignments_NonRevoked");
        }

        var actorUserIndex = modelBuilder.Entity<AuthActorEntity>()
            .HasIndex(entity => entity.UserId)
            .IsUnique()
            .HasDatabaseName("UX_AuthActors_UserId");

        if (_databaseOptions.Provider != DatabaseProvider.MySql)
        {
            var actorFilter = _databaseOptions.Provider == DatabaseProvider.PostgresSql
                ? "\"UserId\" IS NOT NULL"
                : "[UserId] IS NOT NULL";

            actorUserIndex.HasFilter(actorFilter);
        }
    }
}
