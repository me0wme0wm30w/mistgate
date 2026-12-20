using Microsoft.Extensions.Logging;
using Google.Protobuf;
using Mistgate.Game.Bosses;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.DeadValley;
using Mistgate.Game.Instances;
using Mistgate.Game.Navigation;
using Mistgate.Game.World;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.Combat.Spawning;

/// <summary>
/// Monster population of a zone: the first fill (quest/file spawn points snapped to the navmesh, field fill when terrain is
/// known, generated packs for instance dungeons without spawn data), single monsters under the per-point cap, body clean-up
/// and respawn. Bosses placed by their event schedule (Game.Bosses.BossScheduleRegistry) are left out of the regular population,
/// and the Dead Valley gets none (its battle schedule places its monsters).
/// </summary>
public sealed class MonsterSpawnRegistry(
    MonsterDataRegistry monsterData,
    NavigationRegistry navigation,
    GameTables data,
    BossScheduleRegistry bossSchedules,
    DeadValleyRulesRegistry deadValley,
    ILogger<MonsterSpawnRegistry> log)
{
    /// <summary>Far above character ids, so monster and player uids never collide.</summary>
    private const long FirstMonsterUid = 0x10_0000_0000;

    private long _nextUid = FirstMonsterUid;

    public void SpawnZone(Zone zone)
    {
        // The Dead Valley places its own monsters on the battle's schedule (DeadValley.DeadValleyWaveRegistry).
        if (deadValley.IsValley(zone.StageId))
        {
            return;
        }

        var points = monsterData.SpawnsFor(zone.StageId)
            .Where(point => !bossSchedules.IsScheduled(point.StageId, point.MonsterId))
            .Select(point => SnapToMesh(zone.StageId, point))
            .ToList();

        if (zone.Instanced && points.Count == 0)
        {
            // dungeon without known spawns: boss + trash packs (Game.Instances)
            var generator = new InstanceSpawnGenerator(data, navigation.Current, monsterData.Template);
            points.AddRange(generator.Generate(zone.StageId));
        }

        if (!zone.Instanced)
        {
            var generator = new FieldSpawnGenerator(data, navigation.Current);
            points.AddRange(generator.Generate(zone.StageId, points, monsterData.Template));
        }

        foreach (var point in points)
        {
            for (var i = 0; i < point.Count; i++)
            {
                Create(zone, point);
            }
        }

        log.LogInformation(
            "monsters: zone {Zone} spawned {Count} monsters at {Points} points",
            zone.Uid,
            zone.Monsters.Count,
            points.Count);
    }

    /// <summary>One monster of the point at a random spot in its radius. Null = unknown monster or the point is full.</summary>
    public MonsterEntity? Create(Zone zone, MonsterSpawnPoint spawnPoint)
    {
        if (monsterData.Template(spawnPoint.MonsterId) is not { } template)
        {
            return null;
        }

        // population cap: never more live monsters on a point than it defines
        if (zone.Monsters.Values.Count(monster => ReferenceEquals(monster.Spawn, spawnPoint)) >= spawnPoint.Count)
        {
            return null;
        }

        var position = RandomSpotNear(zone.StageId, spawnPoint);
        var now = DateTime.UtcNow;

        var created = new MonsterEntity
        {
            Uid = (ulong)Interlocked.Increment(ref _nextUid),
            ZoneUid = zone.Uid,
            Template = template,
            Spawn = spawnPoint,
            Home = position,
            Hp = template.MaxHp,
            Position = position.Clone(),
            Destination = position.Clone(),
            Degree = spawnPoint.Yaw ?? Random.Shared.Next(-180, 180),
            NormalsLeft = MonsterRolls.NormalBurst(template),
            NextRoamAt = now.AddSeconds(MonsterRolls.Between(template.ActivityDelayMin, template.ActivityDelayMax)),
        };

        zone.Monsters[created.Uid] = created;

        return created;
    }

    /// <summary>
    /// Body clean-up then respawn (caller holds the monster lock); outside instances a monster that never respawns
    /// (<see cref="MonsterSpawnPoint.NoRespawn"/>) is removed once its body is cleared. Returns true when the monster must
    /// be replaced by a fresh one.
    /// </summary>
    public static bool StepDead(Zone zone, MonsterEntity monster, DateTime now, List<(PacketType, IMessage)> outbox)
    {
        if (!monster.Despawned && now >= monster.DiedAt.AddSeconds(monster.Template.BodyClearSeconds))
        {
            monster.Despawned = true;
            outbox.Add((PacketType.GameClientDisappearEntity, monster.ToDisappear(reason: 0)));
        }

        // a monster that never respawns leaves the zone once its body is cleared
        if (!zone.Instanced && monster.Despawned && monster.Spawn.Respawn >= MonsterSpawnPoint.NoRespawn)
        {
            zone.Monsters.TryRemove(monster.Uid, out _);
            return false;
        }

        // instance dungeons do not respawn: the body stays (despawned) so clear checks can count the dead
        var respawnDue = !zone.Instanced && monster.Despawned && now >= monster.DiedAt + monster.Spawn.Respawn;

        return respawnDue && zone.Monsters.TryRemove(monster.Uid, out _);
    }

    /// <summary>
    /// Quest/script spawn coordinates are actor positions (~capsule height above ground): put them on the navmesh.
    /// </summary>
    private MonsterSpawnPoint SnapToMesh(int stageId, MonsterSpawnPoint point)
    {
        var navMesh = navigation.Current;
        if (!navMesh.HasTerrain(stageId))
        {
            return point;
        }

        if (navMesh.GroundZ(stageId, point.X, point.Y, point.Z) is { } groundZ)
        {
            return point with { Z = groundZ };
        }

        var origin = new _vector3 { X = point.X, Y = point.Y, Z = point.Z };
        if (navMesh.NearestWalkable(stageId, origin) is { } walkable)
        {
            return point with { X = walkable.X, Y = walkable.Y, Z = walkable.Z };
        }

        return point;
    }

    private _vector3 RandomSpotNear(int stageId, MonsterSpawnPoint spawnPoint)
    {
        var angle = Random.Shared.NextDouble() * Math.PI * 2;
        var distance = Math.Sqrt(Random.Shared.NextDouble()) * spawnPoint.Radius;
        var position = new _vector3
        {
            X = spawnPoint.X + (float)(Math.Cos(angle) * distance),
            Y = spawnPoint.Y + (float)(Math.Sin(angle) * distance),
            Z = spawnPoint.Z,
        };

        if (navigation.Current.GroundZ(stageId, position.X, position.Y, position.Z) is { } groundZ)
        {
            position.Z = groundZ;
        }
        else if (navigation.Current.HasTerrain(stageId))
        {
            // scattered off the mesh (into a wall / over a cliff): back to the point
            position = new _vector3 { X = spawnPoint.X, Y = spawnPoint.Y, Z = spawnPoint.Z };
        }

        return position;
    }
}
