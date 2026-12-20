using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Items;

namespace Mistgate.Persistence.Configurations;

public sealed class ItemCollectionEntryConfiguration : IEntityTypeConfiguration<ItemCollectionEntry>
{
    public void Configure(EntityTypeBuilder<ItemCollectionEntry> builder)
    {
        builder.ToTable("character_item_collections");
        builder.HasKey(c => new { c.CharacterId, c.CollectionId, c.Slot });
    }
}
