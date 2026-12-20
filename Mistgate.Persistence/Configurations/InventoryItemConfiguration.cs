using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Items;

namespace Mistgate.Persistence.Configurations;

public sealed class InventoryItemConfiguration : IEntityTypeConfiguration<InventoryItem>
{
    public void Configure(EntityTypeBuilder<InventoryItem> builder)
    {
        builder.ToTable("character_items");
        builder.HasKey(i => i.Id);

        builder.HasIndex(i => new { i.CharacterId, i.ItemIndex });

        builder.OwnsMany(i => i.RandomOptions, option =>
        {
            option.ToTable("character_item_options");
            option.WithOwner().HasForeignKey("ItemId");
            option.Property<int>("Id");
            option.HasKey("Id");
        });
    }
}
