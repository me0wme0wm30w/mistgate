using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Growth;

namespace Mistgate.Persistence.Configurations;

public sealed class CharacterSlotBindingConfiguration : IEntityTypeConfiguration<CharacterSlotBinding>
{
    public void Configure(EntityTypeBuilder<CharacterSlotBinding> builder)
    {
        builder.ToTable("character_slot_bindings");
        builder.HasKey(b => new { b.CharacterId, b.Kind, b.Owner, b.Slot });

        builder.Property(b => b.Kind).HasConversion<int>();
    }
}
