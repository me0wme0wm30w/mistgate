using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Guilds;

namespace Mistgate.Persistence.Configurations;

public sealed class GuildOptionConfiguration : IEntityTypeConfiguration<GuildOption>
{
    public void Configure(EntityTypeBuilder<GuildOption> builder)
    {
        builder.ToTable("guild_options");
        builder.HasKey(o => new { o.GuildId, o.OptionType });
    }
}
