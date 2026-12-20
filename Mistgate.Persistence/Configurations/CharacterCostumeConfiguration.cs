using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Costumes;

namespace Mistgate.Persistence.Configurations;

public sealed class CharacterCostumeConfiguration : IEntityTypeConfiguration<CharacterCostume>
{
    public void Configure(EntityTypeBuilder<CharacterCostume> builder)
    {
        builder.ToTable("character_costumes");
        builder.HasKey(c => new { c.CharacterId, c.CostumeId });
    }
}
