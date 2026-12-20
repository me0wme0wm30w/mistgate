using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Mastery;

namespace Mistgate.Persistence.Configurations;

public sealed class CharacterMasteryConfiguration : IEntityTypeConfiguration<CharacterMastery>
{
    public void Configure(EntityTypeBuilder<CharacterMastery> builder)
    {
        builder.ToTable("character_masteries");
        builder.HasKey(m => new { m.CharacterId, m.SlotIndex });
    }
}
