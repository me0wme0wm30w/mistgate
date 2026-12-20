using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Force;

namespace Mistgate.Persistence.Configurations;

public sealed class CharacterForceBloodConfiguration : IEntityTypeConfiguration<CharacterForceBlood>
{
    public void Configure(EntityTypeBuilder<CharacterForceBlood> builder)
    {
        builder.ToTable("character_force_bloods");
        builder.HasKey(b => new { b.CharacterId, b.ForceId, b.BloodSlotId });
    }
}
