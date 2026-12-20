using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Characters;

namespace Mistgate.Persistence.Configurations;

public sealed class CharacterPhaseConfiguration : IEntityTypeConfiguration<CharacterPhase>
{
    public void Configure(EntityTypeBuilder<CharacterPhase> builder)
    {
        builder.ToTable("character_phases");
        builder.HasKey(p => new { p.CharacterId, p.PhaseClass });
    }
}
