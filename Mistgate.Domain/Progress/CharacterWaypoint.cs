namespace Mistgate.Domain.Progress;

/// <summary>An unlocked map waypoint (WAYPOINT.WayPointId).</summary>
public sealed class CharacterWaypoint
{
    public long CharacterId { get; set; }
    public int WaypointId { get; set; }
    public DateTime OpenedAt { get; set; } = DateTime.UtcNow;
}
