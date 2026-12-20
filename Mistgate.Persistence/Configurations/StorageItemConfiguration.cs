using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Items;

namespace Mistgate.Persistence.Configurations;

public sealed class StorageItemConfiguration : IEntityTypeConfiguration<StorageItem>
{
    public void Configure(EntityTypeBuilder<StorageItem> builder)
    {
        builder.ToTable("character_storage_items");
        builder.HasKey(i => i.Id);

        builder.Property(i => i.Kind).HasConversion<int>();

        builder.HasIndex(i => new { i.CharacterId, i.Kind, i.ItemIndex });
    }
}
