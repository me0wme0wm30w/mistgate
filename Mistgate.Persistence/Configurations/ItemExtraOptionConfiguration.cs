using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Items;

namespace Mistgate.Persistence.Configurations;

public sealed class ItemExtraOptionConfiguration : IEntityTypeConfiguration<ItemExtraOption>
{
    public void Configure(EntityTypeBuilder<ItemExtraOption> builder)
    {
        builder.ToTable("character_item_extra_options");
        builder.HasKey(o => new { o.ItemUid, o.Kind, o.Slot });

        builder.Property(o => o.Kind).HasConversion<int>();
    }
}
