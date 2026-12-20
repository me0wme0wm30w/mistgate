using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Force;

namespace Mistgate.Persistence.Configurations;

public sealed class CharacterForceConfiguration : IEntityTypeConfiguration<CharacterForce>
{
    public void Configure(EntityTypeBuilder<CharacterForce> builder)
    {
        builder.ToTable("character_forces");
        builder.HasKey(f => new { f.CharacterId, f.ForceId });
    }
}
