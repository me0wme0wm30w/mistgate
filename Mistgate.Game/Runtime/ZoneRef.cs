using Mistgate.Game.World;

namespace Mistgate.Game.Runtime;

/// <summary>
/// Where something saved in a snapshot stands: an open-world zone is found again by its world and stage, an instance
/// zone (dungeon, battlefield) by its uid once the instance is back.
/// </summary>
public sealed record ZoneRef(long Uid, int WorldId, int StageId, bool Instanced)
{
    public static ZoneRef Of(Zone zone) => new(zone.Uid, zone.WorldId, zone.StageId, zone.Instanced);

    /// <summary>The live zone, or null when it is an instance that did not come back.</summary>
    public Zone? Resolve(WorldService world) => Instanced ? world.FindZone(Uid) : world.ZoneFor(WorldId, StageId);
}
