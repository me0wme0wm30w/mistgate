using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Progress;

namespace Mistgate.Persistence.Configurations;

public sealed class CharacterFameScoreConfiguration : IEntityTypeConfiguration<CharacterFameScore>
{
    public void Configure(EntityTypeBuilder<CharacterFameScore> builder)
    {
        builder.ToTable("character_fame_score");
        builder.HasKey(score => new { score.CharacterId, score.FameQuestId });
    }
}
