using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Progress;

namespace Mistgate.Persistence.Configurations;

public sealed class CharacterPlayDataConfiguration : IEntityTypeConfiguration<CharacterPlayData>
{
    public void Configure(EntityTypeBuilder<CharacterPlayData> builder)
    {
        builder.ToTable("character_play_data");
        builder.HasKey(p => new { p.CharacterId, p.PlayDataId });
    }
}
