using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Characters;

namespace Mistgate.Persistence.Configurations;

public sealed class CharacterProfileConfiguration : IEntityTypeConfiguration<CharacterProfile>
{
    public void Configure(EntityTypeBuilder<CharacterProfile> builder)
    {
        builder.ToTable("character_profiles");
        builder.HasKey(p => p.CharacterId);

        builder.Property(p => p.Profile).HasMaxLength(256);
        builder.Property(p => p.CustomTitle).HasMaxLength(64);
        // renamed in code, columns keep their original names (no data migration)
        builder.Property(p => p.PlayerKillMode).HasColumnName("PkMode");
        builder.Property(p => p.AlignmentPoints).HasColumnName("PkPoint");
    }
}
