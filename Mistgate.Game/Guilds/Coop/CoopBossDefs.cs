using Mistgate.Game.Warp;
using Mistgate.GameData;
using Mistgate.GameData.Quests;

namespace Mistgate.Game.Guilds.Coop;

/// <summary>
/// Reads the coop bosses of GUILD_COOP_MISSION_GROUP. The summon object stands at the Location of the group's WayPoint in
/// WAYPOINT_&lt;StageId&gt;; a group whose marker cannot be found has no boss. The boss appears on the stage's boss spawn
/// point: the group's PosID names a point of the stage's spawn data, which the tables do not hold, so the spot is the
/// stage's "[Spawn Point]" map marker (WayPointType 6) closest to the group marker, else the group marker itself. On
/// every coop stage that marker is named after the group's boss and stands exactly at the group marker's Location (see
/// docs/inferred-data.md).
/// </summary>
public static class CoopBossDefs
{
    private const int RewardSlots = 2;
    private const int SpawnPointMarker = 6;

    public static Dictionary<int, CoopBossDef> Load(GameTables data)
    {
        return data.Table("GUILD_COOP_MISSION_GROUP").Rows
            .Select(row => Read(data, row))
            .OfType<CoopBossDef>()
            .ToDictionary(boss => boss.GroupId);
    }

    private static CoopBossDef? Read(GameTables data, CsvRow row)
    {
        var stageId = row.Int("StageId");
        var marker = data.Table($"WAYPOINT_{stageId}").Find("UniqueID", row.Int("WayPoint"));
        if (row.Int("CoopBossId") <= 0 || marker is null)
        {
            return null;
        }

        var (x, y, z) = QuestTable.Coordinate(marker["Location"]);
        var bossSpot = SpawnPointNear(data, stageId, x, y) ?? [x, y, z];

        return new CoopBossDef(
            row.Int("GuildCoopMissionGroupId"),
            row.Int("CoopBossId"),
            stageId,
            row.Int("ObjectId"),
            x,
            y,
            z,
            bossSpot,
            row.Int("Guild_MailPresetId"),
            Rewards(row, "Guild_CoopReward"),
            row.Int("MVP_MailPresetId"),
            Rewards(row, "MVP_CoopReward"));
    }

    private static float[]? SpawnPointNear(GameTables data, int stageId, float x, float y)
    {
        return data.Table($"WAYPOINT_{stageId}").Rows
            .Where(row => row.Int("WayPointType") == SpawnPointMarker)
            .Select(row => WaypointFinder.ParseXyz(row["Location"]))
            .Where(spot => spot.Any(axis => axis != 0))
            .MinBy(spot => (spot[0] - x) * (spot[0] - x) + (spot[1] - y) * (spot[1] - y));
    }

    private static List<CoopMissionReward> Rewards(CsvRow row, string prefix)
    {
        return Enumerable.Range(1, RewardSlots)
            .Select(slot => new CoopMissionReward(
                row.Int($"{prefix}Type{slot}"),
                row.Int($"{prefix}Id{slot}"),
                row.Long($"{prefix}Count{slot}")))
            .Where(reward => reward.Type > 0 && reward.Id > 0 && reward.Count > 0)
            .ToList();
    }
}
