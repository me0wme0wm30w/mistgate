using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Unsealing;

namespace Mistgate.Persistence.Configurations;

public sealed class UnsealingSlotConfiguration : IEntityTypeConfiguration<UnsealingSlot>
{
    public void Configure(EntityTypeBuilder<UnsealingSlot> builder)
    {
        builder.ToTable("character_unsealing_slots");
        builder.HasKey(u => new { u.CharacterId, u.Slot });
    }
}
