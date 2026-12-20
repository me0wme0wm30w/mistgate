using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Skills;

namespace Mistgate.Persistence.Configurations;

public sealed class CharacterSkillConfiguration : IEntityTypeConfiguration<CharacterSkill>
{
    public void Configure(EntityTypeBuilder<CharacterSkill> builder)
    {
        builder.ToTable("character_skills");
        builder.HasKey(s => new { s.CharacterId, s.SkillIndex });
    }
}
