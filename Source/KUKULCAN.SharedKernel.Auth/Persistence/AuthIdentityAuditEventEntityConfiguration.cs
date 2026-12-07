using KUKULCAN.SharedKernel.Auth.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace KUKULCAN.SharedKernel.Auth.Persistence;

/// <summary>Configures immutable identity audit events.</summary>
public sealed class AuthIdentityAuditEventEntityConfiguration : IEntityTypeConfiguration<AuthIdentityAuditEventEntity>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<AuthIdentityAuditEventEntity> builder)
    {
        builder.ToTable("IdentityAuditEvents");
        builder.HasKey(entity => entity.EventId);
        builder.Property(entity => entity.Operation).IsRequired().HasMaxLength(128);
        builder.Property(entity => entity.OccurredAtUtc).IsRequired();
        builder.Property(entity => entity.Result).IsRequired().HasMaxLength(32);
        builder.Property(entity => entity.Reason).HasMaxLength(1000);
        builder.Property(entity => entity.Provider).HasMaxLength(100);
        builder.HasIndex(entity => new { entity.UserId, entity.OccurredAtUtc });
        builder.HasIndex(entity => new { entity.ActorId, entity.OccurredAtUtc });
    }
}
