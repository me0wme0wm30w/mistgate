using Mistgate.Config;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Combat.Spawning;
using Mistgate.Game.Instances;
using Mistgate.Game.Warp;
using Mistgate.GameData;

namespace Mistgate.Game.Bosses;

/// <summary>
/// The world / event boss schedules of EVENT_TIMELINE (rows with a SpawnBossID): only boss-grade monsters on an
/// open-world stage are placed by the schedule (the other rows drive helpers of instanced content). Times are in the
/// content clock (UTC + <see cref="ServerConfig.ContentClockUtcOffsetHours"/>). A scheduled boss is never part of the
/// regular population of its stage.
/// </summary>
public sealed class BossScheduleRegistry(
    GameTables data,
    ServerConfig config,
    MonsterDataRegistry monsters,
    InstanceDefRegistry instances,
    BossSpotRegistry spots)
{
    /// <summary>WAYPOINT_&lt;stage&gt;.WayPointType of the monster map markers (WayPointName = the monster's NameSid).</summary>
    private const int MonsterMarkerType = 2;

    private IReadOnlyList<BossSchedule>? _all;
    private IReadOnlyList<BossSchedule>? _placed;
    private HashSet<(int StageId, int BossId)>? _scheduled;
    private readonly Dictionary<int, float[]?> _sharedSpots = [];

    /// <summary>Every EVENT_TIMELINE row with a SpawnBossID, table order.</summary>
    public IReadOnlyList<BossSchedule> All => _all ??= data.Table("EVENT_TIMELINE").Rows
        .Where(row => row.Long("SpawnBossID") > 0)
        .Select(BossSchedule.From)
        .ToList();

    /// <summary>The schedules that place a boss in an open-world zone.</summary>
    public IReadOnlyList<BossSchedule> Placed => _placed ??= All.Where(IsPlaced).ToList();

    public TimeSpan ClockOffset => TimeSpan.FromHours(config.ContentClockUtcOffsetHours);

    public DateTime ClockOf(DateTime utc) => utc + ClockOffset;

    public DateTime UtcOf(DateTime clock) => clock - ClockOffset;

    public bool IsEventBoss(int monsterId) => All.Any(schedule => schedule.BossId == monsterId);

    /// <summary>The boss is placed on the stage by its schedule, so regular spawns leave it out.</summary>
    public bool IsScheduled(int stageId, int monsterId)
    {
        _scheduled ??= Placed.Select(schedule => (schedule.StageId, schedule.BossId)).ToHashSet();

        return _scheduled.Contains((stageId, monsterId));
    }

    /// <summary>
    /// Where the boss stands: the stage's map marker named after the boss, else where the stage's regular spawn data
    /// puts that monster, else where the item links and missions of the tables send the player to it
    /// (<see cref="BossSpotRegistry"/>), else the spot another boss row of the same map and spawn position
    /// (<see cref="SharedSpotOf"/>) has. Null = the tables give no place for it.
    /// </summary>
    public MonsterSpawnPoint? SpawnPointOf(BossSchedule schedule)
    {
        var at = DirectSpotOf(schedule) ?? SharedSpotOf(schedule);
        if (at is null)
        {
            return null;
        }

        return new MonsterSpawnPoint(
            schedule.StageId,
            schedule.BossId,
            at[0],
            at[1],
            at[2],
            0,
            1,
            ScheduledBoss.NoRespawn,
            "timeline");
    }

    /// <summary>
    /// The spot of the other boss rows drawn on the same map (STAGE.GraphicLevel) with the same SpawnBossPosID: the rows of
    /// one map number their boss spots, so the same number is the same place on every stage of that map (the most
    /// common spot wins). Without one, the spot the same boss has on another stage of that map. Null = none.
    /// </summary>
    public float[]? SharedSpotOf(BossSchedule schedule)
    {
        lock (_sharedSpots)
        {
            if (!_sharedSpots.TryGetValue(schedule.TimelineId, out var spot))
            {
                spot = _sharedSpots[schedule.TimelineId] = FindSharedSpot(schedule);
            }

            return spot;
        }
    }

    private float[]? FindSharedSpot(BossSchedule schedule)
    {
        var map = MapOf(schedule.StageId);
        if (map.Length == 0)
        {
            return null;
        }

        var sameMap = All
            .Where(other => other.TimelineId != schedule.TimelineId && MapOf(other.StageId) == map)
            .ToList();

        return MostCommonSpot(sameMap.Where(other => schedule.PosId > 0 && other.PosId == schedule.PosId))
            ?? MostCommonSpot(sameMap.Where(other => other.BossId == schedule.BossId));
    }

    private float[]? MostCommonSpot(IEnumerable<BossSchedule> rows) =>
        rows.Select(DirectSpotOf)
            .OfType<float[]>()
            .GroupBy(spot => (spot[0], spot[1], spot[2]))
            .OrderByDescending(group => group.Count())
            .Select(group => group.First())
            .FirstOrDefault();

    private string MapOf(int stageId) => data.Stages.TryGetValue(stageId, out var stage) ? stage.GraphicLevel : "";

    private float[]? DirectSpotOf(BossSchedule schedule) =>
        MarkerOf(schedule) ?? RegularSpotOf(schedule) ?? spots.SpotOf(schedule.StageId, schedule.BossId);

    private bool IsPlaced(BossSchedule schedule)
    {
        return monsters.Template(schedule.BossId) is { IsBoss: true }
            && data.Stages.ContainsKey(schedule.StageId)
            && !instances.IsInstanceStage(schedule.StageId);
    }

    private float[]? MarkerOf(BossSchedule schedule)
    {
        var nameSid = monsters.Row(schedule.BossId)?.Int("NameSid") ?? 0;
        if (nameSid == 0)
        {
            return null;
        }

        IEnumerable<CsvRow> markers =
            [.. data.Table($"WAYPOINT_{schedule.StageId}_Global").Rows, .. data.Table($"WAYPOINT_{schedule.StageId}").Rows];

        return markers
            .Where(row => row.Int("WayPointType") == MonsterMarkerType && row.Int("WayPointName") == nameSid)
            .Select(row => WaypointFinder.ParseXyz(row["Location"]))
            .FirstOrDefault(position => position.Any(axis => axis != 0));
    }

    private float[]? RegularSpotOf(BossSchedule schedule)
    {
        return monsters.SpawnsFor(schedule.StageId)
            .Where(point => point.MonsterId == schedule.BossId)
            .Select(point => new[] { point.X, point.Y, point.Z })
            .FirstOrDefault();
    }
}
