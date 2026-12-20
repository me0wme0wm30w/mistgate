using Mistgate.Config;
using Mistgate.Game.Warp;
using Mistgate.Game.World;
using Mistgate.GameData;

namespace Mistgate.Game.PlayerKill;

/// <summary>
/// The safe areas of the stages, where players cannot attack each other (derived from the game tables, see
/// docs/inferred-data.md). A stage has safe areas when its STAGE.SafetyArea names a safe area file; the file itself is
/// not part of the tables, so the areas are placed around the stage's safety revival spots: every REVIVAL safety warp
/// (SafetyWarpId01-05, ChangeSafetyWarpId01-05) whose WARP_LOCATION arrives on that stage, the spot where a player who
/// chooses to "resurrect at a safe zone" comes back. Each area reaches <see cref="ServerConfig.SafeAreaRadius"/> around its
/// spot, or the revival scatter (REVIVAL.SafetyWarpRadius) when that is wider.
/// </summary>
public sealed class SafeAreaRegistry(GameTables data, ServerConfig config)
{
    private const string NoFile = "0";

    private static readonly string[] WarpColumns =
    [
        .. Enumerable.Range(1, 5).Select(slot => $"SafetyWarpId0{slot}"),
        .. Enumerable.Range(1, 5).Select(slot => $"ChangeSafetyWarpId0{slot}"),
    ];

    private Dictionary<int, List<SafeArea>>? _spots;

    /// <summary>The safe areas of a stage at the configured radius (none when the radius is 0).</summary>
    public IReadOnlyList<SafeArea> Of(int stageId)
    {
        _spots ??= LoadSpots();

        var radius = config.SafeAreaRadius;
        if (radius <= 0 || !_spots.TryGetValue(stageId, out var spots))
        {
            return [];
        }

        return spots.Select(spot => spot with { Radius = Math.Max(spot.Radius, radius) }).ToList();
    }

    /// <summary>The point (UE X, Y) lies in a safe area of the stage.</summary>
    public bool Covers(int stageId, float x, float y) => Of(stageId).Any(area => area.Covers(x, y));

    /// <summary>The player stands in a safe area of the stage.</summary>
    public bool Holds(int stageId, PlayerEntity player) => Covers(stageId, player.Position.X, player.Position.Y);

    private Dictionary<int, List<SafeArea>> LoadSpots()
    {
        var withAreas = data.Table("STAGE").Rows
            .Where(row => row["SafetyArea"].Length > 0 && row["SafetyArea"] != NoFile)
            .Select(row => row.Int("StageID"))
            .ToHashSet();

        var warps = data.Table("WARP_LOCATION");

        return data.Table("REVIVAL").Rows
            .SelectMany(revival => WarpColumns
                .Select(column => warps.Find("WarpId", revival.Int(column)))
                .OfType<CsvRow>()
                .Select(warp => SpotOf(warp, revival.Float("SafetyWarpRadius"))))
            .Where(spot => withAreas.Contains(spot.StageId))
            .GroupBy(spot => (spot.StageId, spot.X, spot.Y))
            .Select(same => same.MaxBy(spot => spot.Radius)!)
            .GroupBy(spot => spot.StageId)
            .ToDictionary(group => group.Key, group => group.ToList());
    }

    private static SafeArea SpotOf(CsvRow warp, float scatter)
    {
        var at = WaypointFinder.ParseXyz(warp["Coordinate"]);

        return new SafeArea(warp.Int("Arrival_StageId"), at[0], at[1], Math.Max(0, scatter));
    }
}
