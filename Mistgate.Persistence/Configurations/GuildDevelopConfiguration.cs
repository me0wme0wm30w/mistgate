using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Guilds;

namespace Mistgate.Persistence.Configurations;

public sealed class GuildDevelopConfiguration : IEntityTypeConfiguration<GuildDevelop>
{
    public void Configure(EntityTypeBuilder<GuildDevelop> builder)
    {
        builder.ToTable("guild_develops");
        builder.HasKey(d => new { d.GuildId, d.DevId });
    }
}
