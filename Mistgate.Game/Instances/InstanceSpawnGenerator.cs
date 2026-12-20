using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Combat.Spawning;
using Mistgate.Game.Navigation;
using Mistgate.Game.Rewards;
using Mistgate.Game.Warp;
using Mistgate.GameData;

namespace Mistgate.Game.Instances;

/// <summary>
/// Monsters for an instance dungeon stage that has no spawn list. The official layouts are server-only (not in the
/// client tables), so GameData/spawns/*.json overrides a stage completely and this is the evidence-based default:
///  - the entry spot = WARP_LOCATION of INSTANCE_DUNGEON_INFO.PositionLocation1 (position + RotationYaw = forward);
///  - boss arena, where INSTANCE_DUNGEON_SETTING.BossAppearPlayer1WarpXYZ is set (where the boss cutscene warps the
///    players): the DungeonBossMonsterId boss(es) <see cref="ArenaBossOffset"/> units ahead of player 1 along
///    BossAppearPlayer1WarpDirection, facing back, and <see cref="Packs"/> packs evenly spaced on the line entry -> boss;
///  - otherwise <see cref="Packs"/> packs from <see cref="FirstPack"/> units straight ahead of the entry, every
///    <see cref="PackSpacing"/>, and the boss behind the last pack.
/// Trash = MONSTER rows in the boss's id block (id/100 equal, grade 1..2, level within 5 of the boss). With a navmesh
/// every point is put on the ground (points off the mesh are pulled back towards the entry). The arena offset is
/// inferred.
/// </summary>
public sealed class InstanceSpawnGenerator(
    GameTables data,
    INavigation navigation,
    Func<int, MonsterTemplate?> template)
{
    public const int Packs = 3;

    public const int PackSize = 4;

    /// <summary>
    /// First pack this far from the entry (outside monster sight ~1500 so arrivals are not jumped), then every
    /// PackSpacing.
    /// </summary>
    public const float FirstPack = 1800, PackSpacing = 1200, PackRadius = 300;

    /// <summary>
    /// Boss distance in front of the BossAppearPlayer1 warp spot (inferred; the cutscene places players facing the boss).
    /// </summary>
    public const float ArenaBossOffset = 1000;

    private const string PackTag = "instance";
    private const string BossTag = "instance-boss";

    /// <summary>Monster ids of one dungeon family share id / 100.</summary>
    private const int MonsterFamilyBlock = 100;

    private const int MaxTrashLevelGap = 5;
    private const int TrashKinds = 3;

    /// <summary>Points off the mesh are pulled back no closer than this fraction of the line.</summary>
    private const float MinLineFraction = 0.02f;

    private const float LineBackoff = 0.8f;
    private const float MinPlaceDistance = 200;
    private const float PlaceBackoff = 0.7f;
    private const float FacingBack = 180;

    private static readonly TimeSpan NoRespawn = TimeSpan.FromHours(6);

    public List<MonsterSpawnPoint> Generate(int stageId)
    {
        var result = new List<MonsterSpawnPoint>();

        var definition = data.Table("INSTANCE_DUNGEON_INFO").Where("Stage_ID", stageId).FirstOrDefault();
        if (definition is null)
        {
            return result;
        }

        var entry = data.Table("WARP_LOCATION").Find("WarpId", definition.Int("PositionLocation1"));
        if (entry is null)
        {
            return result;
        }

        var entrySpot = WarpService.ParseXyz(entry["Coordinate"]);
        var bosses = RewardService.Longs(definition, "DungeonBossMonsterId")
            .Where(bossId => bossId > 0)
            .Select(bossId => (int)bossId)
            .Where(bossId => template(bossId) is not null)
            .ToList();
        var trash = TrashFor(bosses);

        if (BossArena(data, stageId) is { } arena)
        {
            return ArenaLayout(stageId, entrySpot, arena.Player1, arena.Yaw, bosses, trash);
        }

        var entryYaw = entry.Float("RotationYaw");
        var yaw = ToRadians(entryYaw);
        var (dx, dy) = (MathF.Cos(yaw), MathF.Sin(yaw));

        for (var pack = 1; pack <= Packs && trash.Count > 0; pack++)
        {
            var monsterId = trash[(pack - 1) % trash.Count];
            var distance = FirstPack + PackSpacing * (pack - 1);

            if (Place(stageId, entrySpot, dx, dy, distance) is { } at)
            {
                result.Add(PackAt(stageId, monsterId, at));
            }
        }

        foreach (var bossId in bosses)
        {
            if (Place(stageId, entrySpot, dx, dy, FirstPack + PackSpacing * Packs) is { } at)
            {
                result.Add(new MonsterSpawnPoint(
                    stageId, bossId, at.X, at.Y, at.Z, 0, 1, NoRespawn, BossTag, entryYaw + FacingBack));
            }
        }

        return result;
    }

    /// <summary>
    /// INSTANCE_DUNGEON_SETTING.BossAppearPlayer1WarpXYZ / WarpDirection of a stage (null when unset, "0").
    /// </summary>
    public static (float[] Player1, float Yaw)? BossArena(GameTables data, int stageId)
    {
        var row = data.Table("INSTANCE_DUNGEON_SETTING").Find("StageId", stageId);
        var warpText = row?["BossAppearPlayer1WarpXYZ"].Trim() ?? "";

        if (warpText.Length == 0 || warpText == "0" || !warpText.Contains('='))
        {
            return null;
        }

        return (WarpService.ParseXyz(warpText), row!.Float("BossAppearPlayer1WarpDirection"));
    }

    /// <summary>
    /// The boss spot: <see cref="ArenaBossOffset"/> ahead of player 1 along the warp direction (yaw, degrees).
    /// </summary>
    public static (float X, float Y) ArenaBossSpot(float[] player1, float yawDegrees)
    {
        var yaw = ToRadians(yawDegrees);

        return (player1[0] + MathF.Cos(yaw) * ArenaBossOffset, player1[1] + MathF.Sin(yaw) * ArenaBossOffset);
    }

    private static float ToRadians(float degrees) => degrees * MathF.PI / 180f;

    private static MonsterSpawnPoint PackAt(int stageId, int monsterId, (float X, float Y, float Z) at)
    {
        return new MonsterSpawnPoint(stageId, monsterId, at.X, at.Y, at.Z, PackRadius, PackSize, NoRespawn, PackTag);
    }

    private List<MonsterSpawnPoint> ArenaLayout(
        int stageId,
        float[] entry,
        float[] player1,
        float yaw,
        List<int> bosses,
        List<int> trash)
    {
        var result = new List<MonsterSpawnPoint>();
        var boss = BossSpot(stageId, player1, yaw);

        for (var pack = 1; pack <= Packs && trash.Count > 0; pack++)
        {
            var fraction = pack / (float)(Packs + 1);
            if (OnLine(stageId, entry, boss, fraction) is { } at)
            {
                result.Add(PackAt(stageId, trash[(pack - 1) % trash.Count], at));
            }
        }

        foreach (var bossId in bosses)
        {
            result.Add(new MonsterSpawnPoint(
                stageId, bossId, boss[0], boss[1], boss[2], 0, 1, NoRespawn, BossTag, yaw + FacingBack));
        }

        return result;
    }

    /// <summary>The arena boss spot on the ground; off the mesh it is the warp spot itself.</summary>
    private float[] BossSpot(int stageId, float[] player1, float yaw)
    {
        var (bossX, bossY) = ArenaBossSpot(player1, yaw);
        var boss = new[] { bossX, bossY, player1[2] };
        var bossZ = navigation.HasTerrain(stageId) ? navigation.GroundZ(stageId, bossX, bossY, player1[2]) : player1[2];

        if (bossZ is null)
        {
            (boss[0], boss[1], bossZ) = (player1[0], player1[1], player1[2]);
        }

        boss[2] = bossZ.Value;

        return boss;
    }

    /// <summary>
    /// A point at fraction <paramref name="startFraction"/> of the line from -> to, on the ground (pulled back towards from when off
    /// the mesh).
    /// </summary>
    private (float X, float Y, float Z)? OnLine(int stageId, float[] from, float[] to, float startFraction)
    {
        for (var fraction = startFraction; fraction > MinLineFraction; fraction *= LineBackoff)
        {
            var x = from[0] + (to[0] - from[0]) * fraction;
            var y = from[1] + (to[1] - from[1]) * fraction;
            var z = from[2] + (to[2] - from[2]) * fraction;

            if (!navigation.HasTerrain(stageId))
            {
                return (x, y, z);
            }

            if (navigation.GroundZ(stageId, x, y, z) is { } groundZ)
            {
                return (x, y, groundZ);
            }
        }

        return null;
    }

    /// <summary>Normal monsters of the boss's id block (same dungeon family), closest level first.</summary>
    private List<int> TrashFor(List<int> bosses)
    {
        if (bosses.Count == 0)
        {
            return [];
        }

        var boss = template(bosses[0])!;
        var block = bosses[0] / MonsterFamilyBlock;

        var family = data.Table("MONSTER").Rows
            .Select(row => row.Int("MonsterId"))
            .Where(id => id / MonsterFamilyBlock == block && !bosses.Contains(id))
            .Select(template)
            .OfType<MonsterTemplate>();

        return family
            .Where(monster => monster.Grade is 1 or 2 && Math.Abs(monster.Level - boss.Level) <= MaxTrashLevelGap)
            .OrderBy(monster => Math.Abs(monster.Level - boss.Level))
            .ThenBy(monster => monster.Grade)
            .Select(monster => monster.MonsterId)
            .Take(TrashKinds)
            .ToList();
    }

    private (float X, float Y, float Z)? Place(int stageId, float[] from, float dx, float dy, float dist)
    {
        if (!navigation.HasTerrain(stageId))
        {
            return (from[0] + dx * dist, from[1] + dy * dist, from[2]);
        }

        for (var distance = dist; distance >= MinPlaceDistance; distance *= PlaceBackoff)
        {
            var (x, y) = (from[0] + dx * distance, from[1] + dy * distance);
            if (navigation.GroundZ(stageId, x, y, from[2]) is { } z)
            {
                return (x, y, z);
            }
        }

        return null;
    }
}
