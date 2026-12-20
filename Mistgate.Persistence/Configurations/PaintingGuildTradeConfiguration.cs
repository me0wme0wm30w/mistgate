using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Guilds;

namespace Mistgate.Persistence.Configurations;

public sealed class PaintingGuildTradeConfiguration : IEntityTypeConfiguration<PaintingGuildTrade>
{
    public void Configure(EntityTypeBuilder<PaintingGuildTrade> builder)
    {
        builder.ToTable("guild_painting_trades");
        builder.HasKey(t => t.Id);

        builder.HasIndex(t => new { t.GuildId, t.UserEventId });
    }
}
