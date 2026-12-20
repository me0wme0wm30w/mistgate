using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Characters;

namespace Mistgate.Persistence.Configurations;

public sealed class QuickSlotConfiguration : IEntityTypeConfiguration<QuickSlot>
{
    public void Configure(EntityTypeBuilder<QuickSlot> builder)
    {
        builder.ToTable("character_quickslots");
        builder.HasKey(x => new { x.CharacterId, x.SlotIndex });
    }
}
