using System.Collections.Concurrent;
using Mistgate.Game.Combat;
using Mistgate.Game.Combat.Monsters;

namespace Mistgate.Game.World;

/// <summary>
/// A running instance of a stage: its players, monsters and other entities, and the sector grid (<see cref="Aoi"/>)
/// that decides who sees what.
/// </summary>
public sealed class Zone(long zoneUid, int stageId, float cellSize = AoiGrid.DefaultCellSize)
{
    public long Uid { get; } = zoneUid;

    public int StageId { get; } = stageId;

    /// <summary>True for a private instance (dungeon/raid/party): own uid, no monster respawn, destroyed when empty (Game.Instances).</summary>
    public bool Instanced { get; init; }

    /// <summary>World the zone belongs to (0 = shared by every world: cross-server stage or instance).</summary>
    public int WorldId { get; init; }

    public ConcurrentDictionary<long, PlayerEntity> Players { get; } = new();

    /// <summary>Live monsters of this zone by entity uid (spawned/ticked by Game.Combat.Monsters.MonsterAiRegistry).</summary>
    public ConcurrentDictionary<ulong, MonsterEntity> Monsters { get; } = new();

    /// <summary>Any other visible entity (NPCs, gather/drop objects...) by key; shown/hidden by the AOI like monsters.</summary>
    public ConcurrentDictionary<AoiKey, IWorldEntity> Objects { get; } = new();

    /// <summary>Sector grid (STAGE.BlockSize cells) and per-player views.</summary>
    public AoiGrid Aoi { get; } = new(cellSize);

    /// <summary>Every entity of the zone: players, monsters, objects.</summary>
    public IEnumerable<IWorldEntity> Entities() =>
        Players.Values.Cast<IWorldEntity>()
            .Concat(Monsters.Values.Select(m => (IWorldEntity)new MonsterWorldEntity(m)))
            .Concat(Objects.Values);

    public IWorldEntity? Find(AoiKey key) => key.EntityType switch
    {
        EntityTypes.User => Players.GetValueOrDefault((long)key.Uid),
        EntityTypes.Monster when Monsters.GetValueOrDefault(key.Uid) is { } monster => new MonsterWorldEntity(monster),
        _ => Objects.GetValueOrDefault(key),
    };
}
