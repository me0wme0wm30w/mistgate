using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mistgate.Domain.Progress;

namespace Mistgate.Persistence.Configurations;

public sealed class CharacterWaypointConfiguration : IEntityTypeConfiguration<CharacterWaypoint>
{
    public void Configure(EntityTypeBuilder<CharacterWaypoint> builder)
    {
        builder.ToTable("character_waypoints");
        builder.HasKey(w => new { w.CharacterId, w.WaypointId });
    }
}
