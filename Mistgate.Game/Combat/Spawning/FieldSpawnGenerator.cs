using System.Globalization;
using System.Text.RegularExpressions;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Navigation;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.Combat.Spawning;

/// <summary>
/// Fills a stage beyond its quest spawns so maps are not empty: scatters extra groups of the monster types already known
/// on that stage (whose level fits the stage's MAPUI_AREA MonLevelMin..Max when set) inside the MAPUI_MINI minimap
/// bounds. Only runs when <see cref="INavigation.HasTerrain"/> is true, because without ground heights random points
/// float in the air or sit under the terrain. Points are kept only when they lie on the navmesh (GroundZ) and are
/// reachable from the nearest known spawn (FindPath).
/// </summary>
public sealed partial class FieldSpawnGenerator(GameTables data, INavigation navigation)
{
    public const int GroupsPerStage = 12;

    private const int TriesPerGroup = 10;
    private const int FieldBossGrade = 3;
    private const int LevelTolerance = 2;
    private const float MinGroupSpacing = 1500;
    private const float GroupRadius = 600;
    private const int GroupSize = 4;
    private static readonly TimeSpan GroupRespawn = TimeSpan.FromSeconds(10);

    public List<MonsterSpawnPoint> Generate(
        int stageId,
        IReadOnlyList<MonsterSpawnPoint> known,
        Func<int, MonsterTemplate?> template)
    {
        var result = new List<MonsterSpawnPoint>();
        if (!navigation.HasTerrain(stageId) || known.Count == 0)
        {
            return result;
        }

        var mini = data.Table("MAPUI_MINI").Where("MiniStageId", stageId).FirstOrDefault();
        if (mini is null
            || Xy(mini["MiniMapCoordinateLT"]) is not { } leftTop
            || Xy(mini["MiniMapCoordinateRB"]) is not { } rightBottom)
        {
            return result;
        }

        var kinds = FittingKinds(mini, known, template);
        if (kinds.Count == 0)
        {
            return result;
        }

        var averageZ = known.Average(point => point.Z);

        for (var tries = 0; tries < GroupsPerStage * TriesPerGroup && result.Count < GroupsPerStage; tries++)
        {
            var x = leftTop.X + (float)Random.Shared.NextDouble() * (rightBottom.X - leftTop.X);
            var y = leftTop.Y + (float)Random.Shared.NextDouble() * (rightBottom.Y - leftTop.Y);

            if (navigation.GroundZ(stageId, x, y, averageZ) is not { } z)
            {
                continue;
            }

            if (TooClose(known, result, x, y) || !ReachableFromKnown(stageId, known, x, y, z))
            {
                continue;
            }

            var kind = kinds[Random.Shared.Next(kinds.Count)];
            var spawn = new MonsterSpawnPoint(
                stageId, kind.MonsterId, x, y, z, GroupRadius, GroupSize, GroupRespawn, "field");
            result.Add(spawn);
        }

        return result;
    }

    /// <summary>Non-boss monster types known on the stage whose level fits the stage's MAPUI_AREA range (when set).</summary>
    private List<MonsterTemplate> FittingKinds(
        CsvRow mini,
        IReadOnlyList<MonsterSpawnPoint> known,
        Func<int, MonsterTemplate?> template)
    {
        var area = data.Table("MAPUI_AREA")
            .Where("MiniGroupId", mini.Int("MiniGroupId"))
            .FirstOrDefault(row => row.Int("MonLevelMax") > 0);
        var levelMin = area?.Int("MonLevelMin") ?? 0;
        var levelMax = area?.Int("MonLevelMax") ?? int.MaxValue;

        return known
            .Select(point => template(point.MonsterId))
            .OfType<MonsterTemplate>()
            .Where(monster => monster.Grade < FieldBossGrade)
            .Where(monster => monster.Level >= levelMin - LevelTolerance && monster.Level <= levelMax + LevelTolerance)
            .DistinctBy(monster => monster.MonsterId)
            .ToList();
    }

    private static bool TooClose(IReadOnlyList<MonsterSpawnPoint> known, List<MonsterSpawnPoint> added, float x, float y) =>
        known.Concat(added).Any(point =>
            MathF.Abs(point.X - x) < MinGroupSpacing && MathF.Abs(point.Y - y) < MinGroupSpacing);

    /// <summary>
    /// Must be walkable ground connected to the quest spawns (not a roof top / closed-off island of the navmesh).
    /// </summary>
    private bool ReachableFromKnown(int stageId, IReadOnlyList<MonsterSpawnPoint> known, float x, float y, float z)
    {
        var at = new _vector3 { X = x, Y = y, Z = z };
        var anchor = known.MinBy(point => (point.X - x) * (point.X - x) + (point.Y - y) * (point.Y - y))!;
        var from = new _vector3 { X = anchor.X, Y = anchor.Y, Z = anchor.Z };

        return navigation.FindPath(stageId, from, at) is not null;
    }

    private static (float X, float Y)? Xy(string text)
    {
        var match = XyRegex().Match(text);
        if (!match.Success)
        {
            return null;
        }

        return (
            float.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture),
            float.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture));
    }

    [GeneratedRegex(@"X=(-?[\d.]+),\s*Y=(-?[\d.]+)")]
    private static partial Regex XyRegex();
}
