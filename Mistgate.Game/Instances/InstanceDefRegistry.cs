using System.Collections.Concurrent;
using Mistgate.Game.Rewards;
using Mistgate.GameData;

namespace Mistgate.Game.Instances;

/// <summary>
/// INSTANCE_DUNGEON_INFO (+ INSTANCE_DUNGEON_SETTING timers) parsed once: by DungeonId and by stage; the contests played
/// in an instance of their own (Arena fields, Competitive Raid dungeons: <see cref="ContestInstanceDefs"/>) too.
/// </summary>
public sealed class InstanceDefRegistry(GameTables data)
{
    private const int MillisecondsPerSecond = 1000;
    private const int DefaultTimeLimitSeconds = 3600;
    private const int DefaultExitDelaySeconds = 300;
    private const int EntrySpotColumns = 15;
    private const int RewardCostColumns = 2;
    private const int DropColumns = 8;

    private readonly ConcurrentDictionary<int, InstanceDef?> _byId = new();
    private Dictionary<int, int>? _byStage;

    public InstanceDef? Find(int dungeonId)
    {
        return _byId.GetOrAdd(dungeonId, id =>
            data.Table("INSTANCE_DUNGEON_INFO").Find("DungeonId", id) is { } row
                ? Build(row)
                : ContestInstanceDefs.Build(data, id));
    }

    /// <summary>The instance dungeon played on a stage (null = the stage is not a private instance dungeon).</summary>
    public InstanceDef? ForStage(int stageId)
    {
        _byStage ??= data.Table("INSTANCE_DUNGEON_INFO").Rows
            .Select(row => (StageId: row.Int("Stage_ID"), DungeonId: row.Int("DungeonId")))
            .Concat(ContestInstanceDefs.Stages(data))
            .GroupBy(pair => pair.StageId)
            .ToDictionary(group => group.Key, group => group.First().DungeonId);

        return _byStage.TryGetValue(stageId, out var dungeonId) ? Find(dungeonId) : null;
    }

    public bool IsInstanceStage(int stageId) => ForStage(stageId) is not null;

    private InstanceDef Build(CsvRow row)
    {
        var stageId = row.Int("Stage_ID");
        var setting = data.Table("INSTANCE_DUNGEON_SETTING").Find("StageId", stageId);

        var timeLimit = setting?.Long("Timer1Time") is > 0 and var timer1
            ? (int)(timer1 / MillisecondsPerSecond)
            : row.Int("Timeset");
        var exitDelay = setting?.Long("Timer3Time") is > 0 and var timer3
            ? (int)(timer3 / MillisecondsPerSecond)
            : DefaultExitDelaySeconds;

        var bosses = RewardService.Longs(row, "DungeonBossMonsterId")
            .Where(bossId => bossId > 0)
            .Select(bossId => (int)bossId)
            .ToList();
        var entryWarps = Enumerable.Range(1, EntrySpotColumns)
            .Select(slot => row.Int($"PositionLocation{slot}"))
            .Where(warpId => warpId > 0)
            .ToList();
        var drops = Enumerable.Range(1, DropColumns)
            .Select(slot => row.Int($"DropID{slot:00}"))
            .Where(dropId => dropId > 0)
            .ToList();

        var kind = row.Int("DungeonKind") is >= 1 and <= 3 and var dungeonKind
            ? (InstanceKind)dungeonKind
            : InstanceKind.Solo;
        var clear = bosses.Count > 0 ? InstanceClearCondition.BossKill : InstanceClearCondition.AllMonsters;

        return new InstanceDef(
            row.Int("DungeonId"),
            stageId,
            kind,
            row.Int("EnterLevel"),
            row.Int("NeedEnterType"),
            row.Long("NeedEnterTypeSub"),
            Math.Max(1, row.Int("NeedEnterCount")),
            row.Int("NeedCost01Id"),
            row.Long("NeedCost01Count"),
            row.Int("DungeonCoolTime"),
            timeLimit > 0 ? timeLimit : DefaultTimeLimitSeconds,
            exitDelay,
            clear,
            bosses,
            entryWarps,
            row.Long("RewardExp"),
            RewardCosts(row),
            drops,
            row);
    }

    private static List<(int, long)> RewardCosts(CsvRow row)
    {
        var costs = new List<(int, long)>();
        for (var slot = 1; slot <= RewardCostColumns; slot++)
        {
            if (row.Int($"RewardCost{slot:00}Id") is > 0 and var costId
                && row.Long($"RewardCost{slot:00}Count") is > 0 and var count)
            {
                costs.Add((costId, count));
            }
        }

        return costs;
    }
}
