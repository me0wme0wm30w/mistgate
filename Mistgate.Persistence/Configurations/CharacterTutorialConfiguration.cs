using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Progress;

namespace Mistgate.Persistence.Configurations;

public sealed class CharacterTutorialConfiguration : IEntityTypeConfiguration<CharacterTutorial>
{
    public void Configure(EntityTypeBuilder<CharacterTutorial> builder)
    {
        builder.ToTable("character_tutorials");
        builder.HasKey(t => new { t.CharacterId, t.TutorialGroupId });
    }
}
