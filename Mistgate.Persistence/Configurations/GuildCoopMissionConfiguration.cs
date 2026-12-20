using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Guilds;

namespace Mistgate.Persistence.Configurations;

public sealed class GuildCoopMissionConfiguration : IEntityTypeConfiguration<GuildCoopMission>
{
    public void Configure(EntityTypeBuilder<GuildCoopMission> builder)
    {
        builder.ToTable("guild_coop_missions");
        builder.HasKey(mission => mission.GuildId);

        builder.Property(mission => mission.GuildId).ValueGeneratedNever();
    }
}
