using System.Collections.Concurrent;
using Mistgate.Game.World;

namespace Mistgate.Game.Combat.Monsters;

/// <summary>
/// The zones whose monsters are simulated (every zone a player entered, plus adopted scripted zones).
/// Restart: transient; zones are simulated again as players enter them.
/// </summary>
public sealed class MonsterZoneRegistry
{
    private readonly ConcurrentDictionary<long, Zone> _zones = new();

    public IEnumerable<Zone> Zones => _zones.Values;

    /// <summary>Start simulating the zone. False when it already was.</summary>
    public bool TryAdd(Zone zone) => _zones.TryAdd(zone.Uid, zone);

    public Zone? ZoneOf(PlayerEntity player) => _zones.GetValueOrDefault(player.ZoneUid);

    public MonsterEntity? Find(PlayerEntity player, ulong monsterUid) =>
        ZoneOf(player)?.Monsters.GetValueOrDefault(monsterUid);

    /// <summary>Stop simulating a destroyed instance zone (Game.Instances.InstanceRegistry).</summary>
    public void Forget(long zoneUid)
    {
        if (_zones.TryRemove(zoneUid, out var zone))
        {
            zone.Monsters.Clear();
        }
    }
}
