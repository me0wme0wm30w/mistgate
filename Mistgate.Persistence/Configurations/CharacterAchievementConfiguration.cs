using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Achievements;

namespace Mistgate.Persistence.Configurations;

public sealed class CharacterAchievementConfiguration : IEntityTypeConfiguration<CharacterAchievement>
{
    public void Configure(EntityTypeBuilder<CharacterAchievement> builder)
    {
        builder.ToTable("character_achievements");
        builder.HasKey(a => new { a.CharacterId, a.AchievementId });
    }
}
