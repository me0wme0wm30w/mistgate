using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.PlayerKill;

namespace Mistgate.Persistence.Configurations;

public sealed class DeathPenaltyConfiguration : IEntityTypeConfiguration<DeathPenalty>
{
    public void Configure(EntityTypeBuilder<DeathPenalty> builder)
    {
        builder.ToTable("character_death_penalties");
        builder.HasKey(d => d.Id);

        builder.HasIndex(d => d.CharacterId);
    }
}
