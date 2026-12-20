using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Growth;

namespace Mistgate.Persistence.Configurations;

public sealed class CharacterGrowthConfiguration : IEntityTypeConfiguration<CharacterGrowth>
{
    public void Configure(EntityTypeBuilder<CharacterGrowth> builder)
    {
        builder.ToTable("character_growth");
        builder.HasKey(g => new { g.CharacterId, g.Kind, g.Key });

        builder.Property(g => g.Kind).HasConversion<int>();
    }
}
