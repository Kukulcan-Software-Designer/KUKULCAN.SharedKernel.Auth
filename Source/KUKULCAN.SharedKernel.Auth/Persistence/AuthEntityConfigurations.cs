using KUKULCAN.SharedKernel.Auth.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace KUKULCAN.SharedKernel.Auth.Persistence;

/// <summary>Configures the persisted local authentication user.</summary>
public sealed class AuthUserEntityConfiguration : IEntityTypeConfiguration<AuthUserEntity>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<AuthUserEntity> builder)
    {
        builder.HasKey(entity => entity.UserId);

        builder.Property(entity => entity.Email)
            .IsRequired()
            .HasMaxLength(450);

        builder.HasIndex(entity => entity.Email)
            .IsUnique();

        builder.Property(entity => entity.PasswordHash)
            .IsRequired(false);

        builder.Property(entity => entity.IsActive)
            .IsRequired()
            .HasDefaultValue(true);

        builder.Property(entity => entity.DeletedAtUtc)
            .IsRequired(false);

        builder.HasMany(entity => entity.TenantMemberships)
            .WithOne(entity => entity.User)
            .HasForeignKey(entity => entity.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

/// <summary>Configures persisted tenant memberships for local authentication users.</summary>
public sealed class AuthTenantMembershipEntityConfiguration : IEntityTypeConfiguration<AuthTenantMembershipEntity>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<AuthTenantMembershipEntity> builder)
    {
        builder.HasKey(entity => new { entity.UserId, entity.TenantId });
    }
}

/// <summary>Configures persisted federated identities linked to local authentication users.</summary>
public sealed class AuthFederatedIdentityEntityConfiguration : IEntityTypeConfiguration<AuthFederatedIdentityEntity>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<AuthFederatedIdentityEntity> builder)
    {
        builder.HasKey(entity => new { entity.Provider, entity.Subject });

        builder.Property(entity => entity.Provider)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(entity => entity.Subject)
            .IsRequired()
            .HasMaxLength(450);

        builder.HasOne(entity => entity.User)
            .WithMany(entity => entity.FederatedIdentities)
            .HasForeignKey(entity => entity.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(entity => entity.Links)
            .WithOne(entity => entity.Identity)
            .HasForeignKey(entity => new { entity.Provider, entity.Subject })
            .HasPrincipalKey(entity => new { entity.Provider, entity.Subject })
            .OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Configures immutable federated identity link-period history.</summary>
public sealed class AuthFederatedIdentityLinkEntityConfiguration : IEntityTypeConfiguration<AuthFederatedIdentityLinkEntity>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<AuthFederatedIdentityLinkEntity> builder)
    {
        builder.ToTable("FederatedIdentityLinks");
        builder.HasKey(entity => entity.LinkId);
        builder.Property(entity => entity.Provider).IsRequired().HasMaxLength(100);
        builder.Property(entity => entity.Subject).IsRequired().HasMaxLength(450);
        builder.Property(entity => entity.LinkedAtUtc).IsRequired();
        builder.HasIndex(entity => new { entity.Provider, entity.Subject, entity.LinkedAtUtc })
            .HasDatabaseName("IX_AuthFederatedIdentityLinks_History");
    }
}

/// <summary>Configures the shared module catalog.</summary>
public sealed class AuthModuleEntityConfiguration : IEntityTypeConfiguration<AuthModuleEntity>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<AuthModuleEntity> builder)
    {
        builder.ToTable("Modules");

        builder.HasKey(entity => entity.ModuleId);
        builder.Property(entity => entity.Code).IsRequired().HasMaxLength(128);
        builder.Property(entity => entity.Name).IsRequired().HasMaxLength(200);
        builder.Property(entity => entity.Description).HasMaxLength(1000);
        builder.HasIndex(entity => entity.Code).IsUnique();
    }
}

/// <summary>Configures the atomic permission catalog.</summary>
public sealed class AuthPermissionEntityConfiguration : IEntityTypeConfiguration<AuthPermissionEntity>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<AuthPermissionEntity> builder)
    {
        builder.ToTable("Permissions");

        builder.HasKey(entity => entity.PermissionId);
        builder.HasAlternateKey(entity => new { entity.PermissionId, entity.ModuleId });
        builder.Property(entity => entity.Code).IsRequired().HasMaxLength(128);
        builder.Property(entity => entity.Name).IsRequired().HasMaxLength(200);
        builder.Property(entity => entity.Description).HasMaxLength(1000);

        builder.HasIndex(entity => new { entity.ModuleId, entity.Code }).IsUnique();

        builder.HasOne(entity => entity.Module)
            .WithMany(entity => entity.Permissions)
            .HasForeignKey(entity => entity.ModuleId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Configures the shared business role catalog.</summary>
public sealed class AuthBusinessRoleEntityConfiguration : IEntityTypeConfiguration<AuthBusinessRoleEntity>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<AuthBusinessRoleEntity> builder)
    {
        builder.ToTable("BusinessRoles");

        builder.HasKey(entity => entity.RoleId);
        builder.HasAlternateKey(entity => new { entity.RoleId, entity.ModuleId });
        builder.Property(entity => entity.Code).IsRequired().HasMaxLength(128);
        builder.Property(entity => entity.Name).IsRequired().HasMaxLength(200);
        builder.Property(entity => entity.Description).HasMaxLength(1000);

        builder.HasIndex(entity => new { entity.ModuleId, entity.Code }).IsUnique();

        builder.HasOne(entity => entity.Module)
            .WithMany(entity => entity.Roles)
            .HasForeignKey(entity => entity.ModuleId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Configures role-permission links and enforces module consistency.</summary>
public sealed class AuthBusinessRolePermissionEntityConfiguration
    : IEntityTypeConfiguration<AuthBusinessRolePermissionEntity>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<AuthBusinessRolePermissionEntity> builder)
    {
        builder.ToTable("BusinessRolePermissions");
        builder.HasKey(entity => new { entity.RoleId, entity.PermissionId });

        builder.HasOne(entity => entity.Role)
            .WithMany(entity => entity.Permissions)
            .HasForeignKey(entity => new { entity.RoleId, entity.ModuleId })
            .HasPrincipalKey(entity => new { entity.RoleId, entity.ModuleId })
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(entity => entity.Permission)
            .WithMany(entity => entity.Roles)
            .HasForeignKey(entity => new { entity.PermissionId, entity.ModuleId })
            .HasPrincipalKey(entity => new { entity.PermissionId, entity.ModuleId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Configures immutable tenant-scoped role assignment history.</summary>
public sealed class AuthRoleAssignmentEntityConfiguration : IEntityTypeConfiguration<AuthRoleAssignmentEntity>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<AuthRoleAssignmentEntity> builder)
    {
        builder.ToTable("RoleAssignments");

        builder.HasKey(entity => entity.AssignmentId);
        builder.Property(entity => entity.AssignmentReason).HasMaxLength(1000);
        builder.Property(entity => entity.RevocationReason).HasMaxLength(1000);
        builder.Property(entity => entity.AssignedAtUtc).IsRequired();

        builder.HasOne(entity => entity.TenantMembership)
            .WithMany()
            .HasForeignKey(entity => new { entity.UserId, entity.TenantId })
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(entity => entity.Role)
            .WithMany(entity => entity.Assignments)
            .HasForeignKey(entity => entity.RoleId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(entity => entity.AssignedByActor)
            .WithMany(entity => entity.AssignedRoleAssignments)
            .HasForeignKey(entity => entity.AssignedByActorId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(entity => entity.RevokedByActor)
            .WithMany(entity => entity.RevokedRoleAssignments)
            .HasForeignKey(entity => entity.RevokedByActorId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Configures human, service, and system audit actors.</summary>
public sealed class AuthActorEntityConfiguration : IEntityTypeConfiguration<AuthActorEntity>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<AuthActorEntity> builder)
    {
        builder.ToTable("Actors");

        builder.HasKey(entity => entity.ActorId);
        builder.Property(entity => entity.ActorType)
            .HasConversion(
                actorType => actorType.ToString().ToUpperInvariant(),
                value => Enum.Parse<AuthActorType>(value, ignoreCase: true))
            .HasMaxLength(16)
            .IsRequired();

        builder.Property(entity => entity.Code).IsRequired().HasMaxLength(128);
        builder.Property(entity => entity.Name).HasMaxLength(200);
        builder.HasIndex(entity => entity.Code).IsUnique();
        builder.HasOne(entity => entity.User)
            .WithOne(entity => entity.Actor)
            .HasForeignKey<AuthActorEntity>(entity => entity.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
