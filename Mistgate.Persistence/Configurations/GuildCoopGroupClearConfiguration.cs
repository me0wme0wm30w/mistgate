using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Guilds;

namespace Mistgate.Persistence.Configurations;

public sealed class GuildCoopGroupClearConfiguration : IEntityTypeConfiguration<GuildCoopGroupClear>
{
    public void Configure(EntityTypeBuilder<GuildCoopGroupClear> builder)
    {
        builder.ToTable("guild_coop_group_clears");
        builder.HasKey(clear => new { clear.GuildId, clear.GroupId });
    }
}
