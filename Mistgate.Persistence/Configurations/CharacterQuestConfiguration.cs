using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Quests;

namespace Mistgate.Persistence.Configurations;

public sealed class CharacterQuestConfiguration : IEntityTypeConfiguration<CharacterQuest>
{
    public void Configure(EntityTypeBuilder<CharacterQuest> builder)
    {
        builder.ToTable("character_quests");
        builder.HasKey(q => new { q.CharacterId, q.QuestIndex });

        builder.Property(q => q.State).HasConversion<int>();
    }
}
