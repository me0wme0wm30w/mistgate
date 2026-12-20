using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Characters;

namespace Mistgate.Persistence.Configurations;

public sealed class GameOptionConfiguration : IEntityTypeConfiguration<GameOption>
{
    public void Configure(EntityTypeBuilder<GameOption> builder)
    {
        builder.ToTable("character_options");
        builder.HasKey(x => new { x.CharacterId, x.OptionType });
    }
}
