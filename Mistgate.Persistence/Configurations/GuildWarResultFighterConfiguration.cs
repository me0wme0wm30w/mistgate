using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.GuildWars;

namespace Mistgate.Persistence.Configurations;

public sealed class GuildWarResultFighterConfiguration : IEntityTypeConfiguration<GuildWarResultFighter>
{
    public void Configure(EntityTypeBuilder<GuildWarResultFighter> builder)
    {
        builder.ToTable("guild_war_result_fighters");
        builder.HasKey(f => f.Id);

        builder.HasIndex(f => f.ResultId);
        builder.Ignore(f => f.Total);
    }
}
