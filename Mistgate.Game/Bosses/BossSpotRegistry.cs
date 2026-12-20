using Mistgate.Game.Warp;
using Mistgate.GameData;

namespace Mistgate.Game.Bosses;

/// <summary>
/// Where a monster stands on a stage according to the tables that send the player to it, for bosses whose map has no
/// marker named after them (derived from the game tables, see docs/inferred-data.md):
///  - ITEM_GETWAY_INFO: the "where to obtain" links to a monster (LinkType 2) name its stage and its Location;
///  - QUEST_MISSION / QUEST_REQUEST: the missions to defeat a monster (MissionTarget) name the stage they take place
///    on and the coordinate the mission guide points at.
/// A link counts only on the stage it names and only with a real coordinate; the links come first, then the missions.
/// </summary>
public sealed class BossSpotRegistry(GameTables data)
{
    private const int MonsterLink = 2;

    private Dictionary<(int StageId, int MonsterId), float[]>? _spots;

    /// <summary>The spot the tables point at for the monster on the stage, or null.</summary>
    public float[]? SpotOf(int stageId, int monsterId)
    {
        _spots ??= Load();

        return _spots.GetValueOrDefault((stageId, monsterId));
    }

    private Dictionary<(int StageId, int MonsterId), float[]> Load()
    {
        var links = data.Table("ITEM_GETWAY_INFO").Rows
            .Where(row => row.Int("LinkType") == MonsterLink)
            .Select(row => (Stage: row.Int("StageId"), Monster: row.Int("LinkId"), Spot: WaypointFinder.ParseXyz(row["Location"])));

        var missions = data.Table("QUEST_MISSION").Rows
            .Select(row => (Stage: row.Int("MissionStageId"), Monster: row.Int("MissionTarget"),
                Spot: WaypointFinder.ParseXyz(row["MissionCoordinate"])));

        var requests = data.Table("QUEST_REQUEST").Rows
            .Select(row => (Stage: row.Int("RequestStageId"), Monster: row.Int("MissionTarget"),
                Spot: WaypointFinder.ParseXyz(row["RequestCoordinate"])));

        var spots = new Dictionary<(int StageId, int MonsterId), float[]>();

        foreach (var (stage, monster, spot) in links.Concat(missions).Concat(requests))
        {
            if (stage > 0 && monster > 0 && spot.Any(axis => axis != 0))
            {
                spots.TryAdd((stage, monster), spot);
            }
        }

        return spots;
    }
}
