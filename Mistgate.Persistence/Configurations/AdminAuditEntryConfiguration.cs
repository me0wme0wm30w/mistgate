using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Admin;

namespace Mistgate.Persistence.Configurations;

public sealed class AdminAuditEntryConfiguration : IEntityTypeConfiguration<AdminAuditEntry>
{
    public void Configure(EntityTypeBuilder<AdminAuditEntry> builder)
    {
        builder.ToTable("admin_audit");
        builder.HasKey(entry => entry.Id);

        builder.Property(entry => entry.Actor).HasMaxLength(AdminAuditEntry.MaxActorLength).IsRequired();
        builder.Property(entry => entry.Action).HasMaxLength(AdminAuditEntry.MaxActionLength).IsRequired();
        builder.Property(entry => entry.Target).HasMaxLength(AdminAuditEntry.MaxTargetLength).IsRequired();

        builder.HasIndex(entry => entry.At);
        builder.HasIndex(entry => new { entry.Action, entry.Target });
    }
}
