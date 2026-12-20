using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Skills;

namespace Mistgate.Persistence.Configurations;

public sealed class CharacterSkillDeckSlotConfiguration : IEntityTypeConfiguration<CharacterSkillDeckSlot>
{
    public void Configure(EntityTypeBuilder<CharacterSkillDeckSlot> builder)
    {
        builder.ToTable("character_skill_decks");
        builder.HasKey(s => new { s.CharacterId, s.DeckId, s.SlotId });
    }
}
