using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Mistgate.Game.Combat;
using Mistgate.Game.DeadValley;
using Mistgate.Game.Guilds.Coop;
using Mistgate.Game.Navigation;
using Mistgate.Game.World;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.Objects;

/// <summary>
/// Gather/world objects of every zone: spawned once per zone on its first player (<see cref="EnsureSpawned"/>, hooked
/// from WorldService.EnterAsync; the AOI then shows them like monsters), used up by gathering casts
/// (GatherService) and brought back by a 1 s respawn tick. Spawn lists: GameData/spawns/objects/*.json
/// (<see cref="ObjectSpawnFileEntry"/>; a stage in any file uses only its file spawns), else
/// <see cref="ObjectSpawnGenerator"/>. One clock for everything: <see cref="NowMs"/> (unix ms, the server time the
/// client is given).
/// Placed one-use objects (<see cref="PlaceDrop"/>, <see cref="PlaceTimed"/>) never respawn: the tick removes them once
/// used or expired.
/// Restart: transient; gather objects spawn fresh. Death drops are restored by PlayerKill.DeathDropRegistry.
/// </summary>
public sealed class WorldObjectRegistry(
    GameTables data,
    NavigationRegistry navigation,
    GuildCoopMissionRegistry coopMissions,
    DeadValleyRulesRegistry deadValley,
    TimeProvider time,
    ILogger<WorldObjectRegistry> log)
{
    private const long MillisecondsPerSecond = 1000L;

    /// <summary>Lifetime of a placed object whose OBJECT row has no ObjectLifeTime.</summary>
    private const long DefaultPlacedLifetimeMs = 120_000L;

    /// <summary>A used coop boss summon object stands again after this many seconds.</summary>
    private const int CoopSummonRespawnSeconds = 10;

    private static readonly TimeSpan TickInterval = TimeSpan.FromSeconds(1);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private readonly ConcurrentDictionary<int, WorldObjectDef?> _defs = new();
    private readonly ConcurrentDictionary<int, IReadOnlyList<ObjectSpawnPoint>> _stageSpawns = new();
    private readonly ConcurrentDictionary<long, Zone> _zones = new();
    private readonly ConcurrentDictionary<long, byte> _spawnedZones = new();
    private readonly object _gate = new();
    private Dictionary<int, List<ObjectSpawnPoint>>? _fileSpawns;

    /// <summary>Own uid range: above monster (0x10_0000_0000+) and character ids.</summary>
    private long _nextUid = 0x20_0000_0000;

    private int _started;

    /// <summary>The server clock (unix ms) used for casts, use and respawn times.</summary>
    public static long NowMs => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    public WorldObjectDef? Def(int objectId)
    {
        return _defs.GetOrAdd(objectId, id =>
            data.Table("OBJECT").Find("ObjectId", id) is { } row ? WorldObjectDef.From(row) : null);
    }

    public IReadOnlyList<ObjectSpawnPoint> SpawnsFor(int stageId) => _stageSpawns.GetOrAdd(stageId, LoadSpawns);

    public WorldObject? Find(Zone zone, ulong objectUid)
    {
        var key = new AoiKey(WorldObject.ObjectEntityType, objectUid);

        return zone.Objects.GetValueOrDefault(key) as WorldObject;
    }

    /// <summary>Spawn the zone's objects once (first player in). The caller's AOI refresh shows them.</summary>
    public void EnsureSpawned(Zone zone)
    {
        if (!_spawnedZones.TryAdd(zone.Uid, 0))
        {
            return;
        }

        _zones.TryAdd(zone.Uid, zone);

        foreach (var spawn in SpawnsFor(zone.StageId))
        {
            if (Def(spawn.ObjectId) is not { } objectDef)
            {
                continue;
            }

            var spawned = Spawn(zone, objectDef, spawn);
            zone.Objects[AoiKey.Of(spawned)] = spawned;
        }

        StartTick();

        log.LogInformation("objects: zone {Zone} (stage {Stage}) spawned {Count} objects",
            zone.Uid, zone.StageId, zone.Objects.Values.OfType<WorldObject>().Count());
    }

    /// <summary>
    /// Put a one-use death drop object into the zone at <paramref name="at"/> (shown by the caller's AOI refresh); it is
    /// removed once picked up or when the drop expires.
    /// </summary>
    public WorldObject? PlaceDrop(Zone zone, int objectId, _vector3 at, DeathDrop drop) =>
        Place(zone, objectId, at, "death drop", drop, 0);

    /// <summary>
    /// Put a one-use object into the zone at <paramref name="at"/> for its OBJECT.ObjectLifeTime (ms; shown by the caller's
    /// AOI refresh); it is removed once used or when that time is over. Using it is an ordinary gather.
    /// </summary>
    public WorldObject? PlaceTimed(Zone zone, int objectId, _vector3 at)
    {
        if (Def(objectId) is not { } objectDef)
        {
            return null;
        }

        var lifetime = objectDef.Row.Long("ObjectLifeTime");
        var expiresAt = NowMs + (lifetime > 0 ? lifetime : DefaultPlacedLifetimeMs);

        return Place(zone, objectId, at, "placed", null, expiresAt);
    }

    /// <summary>Show a marker nobody can use (a duel flag, <see cref="WorldObject.Inert"/>) at <paramref name="at"/>
    /// until <paramref name="expiresAtMs"/> or <see cref="WorldObject.Retire"/>.</summary>
    public async Task<WorldObject?> PlantAsync(Zone zone, int objectId, _vector3 at, long expiresAtMs)
    {
        if (Place(zone, objectId, at, "planted", null, expiresAtMs) is not { } planted)
        {
            return null;
        }

        planted.Inert = true;
        await AoiVisibility.RefreshEntityAsync(zone, planted);

        return planted;
    }

    /// <summary>A destroyed instance zone: stop respawning its objects (a zone of that uid would spawn them again).</summary>
    public void Forget(long zoneUid)
    {
        _zones.TryRemove(zoneUid, out _);
        _spawnedZones.TryRemove(zoneUid, out _);
    }

    /// <summary>
    /// One use of the object by a finished cast. Returns false when it was already used up. When this was the last use
    /// the object is gone until <see cref="ObjectSpawnPoint.RespawnSeconds"/> later.
    /// </summary>
    public bool Consume(WorldObject worldObject, long characterId, out bool depleted)
    {
        lock (worldObject)
        {
            worldObject.Casters.Remove(characterId);
            depleted = false;

            if (worldObject.RemainingUses <= 0 || worldObject.RespawnAtMs != 0)
            {
                return false;
            }

            worldObject.RemainingUses--;
            if (worldObject.RemainingUses == 0)
            {
                depleted = true;
                worldObject.RespawnAtMs = NowMs + Math.Max(1, worldObject.Spawn.RespawnSeconds) * MillisecondsPerSecond;
            }

            return true;
        }
    }

    private WorldObject? Place(Zone zone, int objectId, _vector3 at, string source, DeathDrop? drop, long expiresAtMs)
    {
        if (Def(objectId) is not { } objectDef)
        {
            return null;
        }

        var spawn = new ObjectSpawnPoint(zone.StageId, objectId, at.X, at.Y, at.Z, 0, 0, source);
        var placed = new WorldObject
        {
            Uid = (ulong)Interlocked.Increment(ref _nextUid),
            ZoneUid = zone.Uid,
            Def = objectDef,
            Spawn = spawn,
            Position = new _vector3 { X = at.X, Y = at.Y, Z = at.Z },
            MaxUses = 1,
            RemainingUses = 1,
            Drop = drop,
            ExpiresAtMs = expiresAtMs,
        };

        zone.Objects[AoiKey.Of(placed)] = placed;
        _zones.TryAdd(zone.Uid, zone);
        StartTick();

        return placed;
    }

    private WorldObject Spawn(Zone zone, WorldObjectDef objectDef, ObjectSpawnPoint spawn)
    {
        var uses = Random.Shared.Next(objectDef.UsesMin, objectDef.UsesMax + 1);

        return new WorldObject
        {
            Uid = (ulong)Interlocked.Increment(ref _nextUid),
            ZoneUid = zone.Uid,
            Def = objectDef,
            Spawn = spawn,
            Position = new _vector3 { X = spawn.X, Y = spawn.Y, Z = spawn.Z },
            MaxUses = uses,
            RemainingUses = uses,
        };
    }

    /// <summary>The stage's spawn list plus the guild coop boss summon objects standing on it.</summary>
    private IReadOnlyList<ObjectSpawnPoint> LoadSpawns(int stageId) => [.. StageSpawns(stageId), .. CoopSummonSpawns(stageId)];

    private IEnumerable<ObjectSpawnPoint> CoopSummonSpawns(int stageId)
    {
        return coopMissions.Bosses
            .Where(boss => boss.StageId == stageId && boss.ObjectId > 0)
            .DistinctBy(boss => (boss.ObjectId, boss.X, boss.Y))
            .Select(boss => new ObjectSpawnPoint(
                stageId, boss.ObjectId, boss.X, boss.Y, boss.Z, 0, CoopSummonRespawnSeconds, "coop boss"));
    }

    private IReadOnlyList<ObjectSpawnPoint> StageSpawns(int stageId)
    {
        // The Dead Valley has no gather objects: its stat beads are dropped by its monsters and fighters.
        if (deadValley.IsValley(stageId))
        {
            return [];
        }

        if (FileSpawns().TryGetValue(stageId, out var fileSpawns))
        {
            return fileSpawns;
        }

        try
        {
            return new ObjectSpawnGenerator(data, navigation.Current).Generate(stageId, Def);
        }
        catch (Exception exception)
        {
            log.LogWarning(exception, "objects: generating stage {Stage} failed", stageId);
            return [];
        }
    }

    // ---- respawn tick ---------------------------------------------------------------------------------------------

    private void StartTick()
    {
        if (Interlocked.Exchange(ref _started, 1) == 0)
        {
            _ = Task.Run(RunAsync);
        }
    }

    private async Task RunAsync()
    {
        using var timer = new PeriodicTimer(TickInterval, time);
        while (await timer.WaitForNextTickAsync())
        {
            var now = NowMs;
            foreach (var zone in _zones.Values)
            {
                foreach (var worldObject in zone.Objects.Values.OfType<WorldObject>())
                {
                    if (worldObject.Placed)
                    {
                        await RemoveSpentAsync(zone, worldObject, now);
                        continue;
                    }

                    if (worldObject.RespawnAtMs == 0 || now < worldObject.RespawnAtMs)
                    {
                        continue;
                    }

                    Respawn(worldObject);

                    try
                    {
                        await AoiVisibility.RefreshEntityAsync(zone, worldObject);
                    }
                    catch (Exception exception)
                    {
                        log.LogDebug(exception, "objects: respawn broadcast of {Uid} failed", worldObject.Uid);
                    }
                }
            }
        }
    }

    /// <summary>A placed object picked up or expired leaves the zone.</summary>
    private async Task RemoveSpentAsync(Zone zone, WorldObject worldObject, long now)
    {
        if (!worldObject.Spent(now))
        {
            return;
        }

        if (!zone.Objects.TryRemove(AoiKey.Of(worldObject), out _))
        {
            return;
        }

        try
        {
            var (id, message) = worldObject.DisappearPacket(0);
            await zone.SendAllAsync(id, message);
        }
        catch (Exception exception)
        {
            log.LogDebug(exception, "objects: removing placed object {Uid} failed", worldObject.Uid);
        }
    }

    private static void Respawn(WorldObject worldObject)
    {
        lock (worldObject)
        {
            worldObject.MaxUses = Random.Shared.Next(worldObject.Def.UsesMin, worldObject.Def.UsesMax + 1);
            worldObject.RemainingUses = worldObject.MaxUses;
            worldObject.Casters.Clear();
            worldObject.RespawnAtMs = 0;
        }
    }

    private Dictionary<int, List<ObjectSpawnPoint>> FileSpawns()
    {
        lock (_gate)
        {
            if (_fileSpawns is not null)
            {
                return _fileSpawns;
            }

            var result = new Dictionary<int, List<ObjectSpawnPoint>>();
            var tablesDir = data.TablesDir.TrimEnd('/', Path.DirectorySeparatorChar);
            var gameDataDir = Path.GetDirectoryName(tablesDir) ?? data.TablesDir;
            var directory = Path.Combine(gameDataDir, "spawns", "objects");

            if (Directory.Exists(directory))
            {
                foreach (var file in Directory.GetFiles(directory, "*.json"))
                {
                    ReadSpawnFile(file, result);
                }
            }

            return _fileSpawns = result;
        }
    }

    private void ReadSpawnFile(string file, Dictionary<int, List<ObjectSpawnPoint>> into)
    {
        try
        {
            var entries = JsonSerializer.Deserialize<List<ObjectSpawnFileEntry>>(File.ReadAllText(file), Json) ?? [];
            foreach (var entry in entries)
            {
                if (entry.StageId <= 0 || entry.ObjectId <= 0)
                {
                    continue;
                }

                if (!into.TryGetValue(entry.StageId, out var list))
                {
                    into[entry.StageId] = list = [];
                }

                list.Add(new ObjectSpawnPoint(
                    entry.StageId,
                    entry.ObjectId,
                    entry.X,
                    entry.Y,
                    entry.Z,
                    entry.Yaw,
                    Math.Max(1, entry.RespawnSeconds),
                    Path.GetFileName(file)));
            }
        }
        catch (Exception exception)
        {
            log.LogWarning(exception, "objects: bad spawn file {File}", file);
        }
    }
}
