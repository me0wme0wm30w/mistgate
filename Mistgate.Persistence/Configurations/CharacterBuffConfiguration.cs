using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Buffs;

namespace Mistgate.Persistence.Configurations;

public sealed class CharacterBuffConfiguration : IEntityTypeConfiguration<CharacterBuff>
{
    public void Configure(EntityTypeBuilder<CharacterBuff> builder)
    {
        builder.ToTable("character_buff");
        builder.HasKey(b => new { b.CharacterId, b.BuffId });

        builder.HasIndex(b => b.CharacterId);
    }
}
