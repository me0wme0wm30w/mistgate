using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Items;

namespace Mistgate.Persistence.Configurations;

public sealed class PendingItemRerollConfiguration : IEntityTypeConfiguration<PendingItemReroll>
{
    public void Configure(EntityTypeBuilder<PendingItemReroll> builder)
    {
        builder.ToTable("character_pending_rerolls");
        builder.HasKey(r => new { r.CharacterId, r.Kind });

        builder.Property(r => r.Kind).HasConversion<int>();
    }
}
