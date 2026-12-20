using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Guilds;

namespace Mistgate.Persistence.Configurations;

public sealed class GuildHistoryConfiguration : IEntityTypeConfiguration<GuildHistory>
{
    public void Configure(EntityTypeBuilder<GuildHistory> builder)
    {
        builder.ToTable("guild_histories");
        builder.HasKey(h => h.Id);

        builder.HasIndex(h => new { h.GuildId, h.HistoryGroup });
    }
}
