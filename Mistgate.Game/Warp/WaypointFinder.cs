using System.Globalization;
using Mistgate.GameData;

namespace Mistgate.Game.Warp;

/// <summary>Coordinate parsing and nearest-waypoint lookup over the WAYPOINT_&lt;stage&gt; tables.</summary>
internal static class WaypointFinder
{
    private static readonly string[] PositionColumns = ["WarpCoordinate", "Location"];

    /// <summary>"(X=1,Y=2,Z=3)" -> [1,2,3]; missing or unreadable parts stay 0.</summary>
    public static float[] ParseXyz(string text)
    {
        var parts = text.Trim('(', ')', ' ').Split(',', StringSplitOptions.RemoveEmptyEntries);
        var coordinates = new float[3];

        for (var i = 0; i < parts.Length && i < coordinates.Length; i++)
        {
            var value = parts[i].Split('=')[^1];
            float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out coordinates[i]);
        }

        return coordinates;
    }

    /// <summary>
    /// The waypoint row (the _Global table first) with a WarpCoordinate or Location within <paramref name="radius"/> (2D) of
    /// the point, closest wins; null when none is that close.
    /// </summary>
    public static CsvRow? Closest(GameTables data, int stageId, float x, float y, float radius)
    {
        var waypoints = data.Table($"WAYPOINT_{stageId}_Global");
        if (!waypoints.Rows.Any())
        {
            waypoints = data.Table($"WAYPOINT_{stageId}");
        }

        CsvRow? closest = null;
        var closestDistance = radius * (double)radius;

        foreach (var row in waypoints.Rows)
        {
            foreach (var column in PositionColumns)
            {
                var position = ParseXyz(row[column]);
                var dx = (double)(position[0] - x);
                var dy = (double)(position[1] - y);
                var distance = dx * dx + dy * dy;

                if (distance <= closestDistance && row[column].Length > 0)
                {
                    closestDistance = distance;
                    closest = row;
                }
            }
        }

        return closest;
    }
}
