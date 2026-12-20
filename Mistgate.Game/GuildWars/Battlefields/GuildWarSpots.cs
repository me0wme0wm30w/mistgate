using Mistgate.Game.Combat.Spawning;
using Mistgate.Game.Warp;
using Mistgate.GameData;

namespace Mistgate.Game.GuildWars.Battlefields;

/// <summary>Positions of war objectives: table "(X=..,Y=..,Z=..)" cells, map markers and single-monster spawn points.</summary>
public static class GuildWarSpots
{
    /// <summary>WAYPOINT.WayPointType of the war markers: 13 COMPETE (sabuk, strong point, altars), 9 PLUNDER.</summary>
    public const int CompeteWaypointType = 13;

    public const int PlunderWaypointType = 9;

    public static MonsterSpawnPoint Point(int stageId, int monsterId, float x, float y, float z, float? yaw = null) =>
        new(stageId, monsterId, x, y, z, 0, 1, GuildWarRules.NoRespawn, "guildwar", yaw);

    public static MonsterSpawnPoint Point(int stageId, int monsterId, float[] at, float? yaw = null) =>
        Point(stageId, monsterId, at[0], at[1], at[2], yaw);

    public static float[] Xyz(string text) => WarpService.ParseXyz(text);

    /// <summary>A warp target's position (null = none).</summary>
    public static float[]? Of(WarpTarget? target) => target is null ? null : [target.X, target.Y, target.Z];

    public static bool IsZero(float[] point) => point[0] == 0 && point[1] == 0 && point[2] == 0;

    /// <summary>"(a,b,c)" / "a,b" -> positive ints.</summary>
    public static List<int> Ints(string text) =>
        text.Split(',', '(', ')', ' ')
            .Select(part => int.TryParse(part, out var value) ? value : 0)
            .Where(value => value > 0)
            .ToList();

    /// <summary>
    /// Location of a war map marker: the first WAYPOINT_&lt;stage&gt;_Global / WAYPOINT_&lt;stage&gt; row of WayPointType 13 or 9 with
    /// <paramref name="subType"/> (and WayPointName <paramref name="nameSid"/> when given). A stage without its own WAYPOINT table
    /// uses the markers of a stage on the same map (STAGE.GraphicLevel: sabuk fields 202-214 share Sabuk_Siege2 with 201). Null = no marker.
    /// </summary>
    public static float[]? Marker(GameTables data, int stageId, WaypointSubType subType, int nameSid = 0) =>
        Markers(data, stageId, subType, nameSid).FirstOrDefault();

    /// <summary>Every marker of <paramref name="subType"/> on a stage (see <see cref="Marker"/>), table order.</summary>
    public static List<float[]> Markers(GameTables data, int stageId, WaypointSubType subType, int nameSid = 0)
    {
        var rows = WaypointRows(data, stageId);
        if (rows.Count == 0)
        {
            rows = SameMapWaypointRows(data, stageId);
        }

        return rows
            .Where(r => r.Int("WayPointType") is CompeteWaypointType or PlunderWaypointType)
            .Where(r => r.Int("WaypointSubType") == (int)subType)
            .Where(r => nameSid == 0 || r.Int("WayPointName") == nameSid)
            .Select(r => Xyz(r["Location"]))
            .Where(position => !IsZero(position))
            .ToList();
    }

    /// <summary>The waypoint rows of the first other stage (by id) drawn on the same map.</summary>
    private static List<CsvRow> SameMapWaypointRows(GameTables data, int stageId)
    {
        if (!data.Stages.TryGetValue(stageId, out var stage) || stage.GraphicLevel.Length == 0)
        {
            return [];
        }

        var sameMapStages = data.Stages.Values
            .Where(s => s.StageID != stageId && s.GraphicLevel == stage.GraphicLevel)
            .OrderBy(s => s.StageID);

        return sameMapStages
            .Select(s => WaypointRows(data, s.StageID))
            .FirstOrDefault(rows => rows.Count > 0) ?? [];
    }

    private static List<CsvRow> WaypointRows(GameTables data, int stageId) =>
        [.. data.Table($"WAYPOINT_{stageId}_Global").Rows, .. data.Table($"WAYPOINT_{stageId}").Rows];
}
