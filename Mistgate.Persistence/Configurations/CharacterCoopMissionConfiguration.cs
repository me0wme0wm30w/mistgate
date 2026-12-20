using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Quests;

namespace Mistgate.Persistence.Configurations;

public sealed class CharacterCoopMissionConfiguration : IEntityTypeConfiguration<CharacterCoopMission>
{
    public void Configure(EntityTypeBuilder<CharacterCoopMission> builder)
    {
        builder.ToTable("character_coop_missions");
        builder.HasKey(mission => new { mission.CharacterId, mission.MissionId });

        builder.Property(mission => mission.State).HasConversion<int>();

        builder.HasIndex(mission => mission.GuildId);
    }
}
