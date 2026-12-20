using Mistgate.GameData;

namespace Mistgate.Game.Instances;

/// <summary>
/// The instance side of the contests played in a private instance: an Arena match (BATTLE_FIELD_INFO, keyed by
/// BattleFieldId) and a Competitive Raid (COMPETE_DUNGEON_INFO, keyed by DungeonId). The contest runs its own phases;
/// the instance only needs its stage, entry requirements and a time limit past the contest's whole length (the sum of
/// the stage's INSTANCE_DUNGEON_SETTING timers, or the Arena's BattleTime plus its closing countdown) as a safety net.
/// </summary>
public static class ContestInstanceDefs
{
    public const string ArenaTable = "BATTLE_FIELD_INFO";
    public const string CompeteRaidTable = "COMPETE_DUNGEON_INFO";

    private const int MillisecondsPerSecond = 1000;
    private const int TimerCount = 4;

    /// <summary>Margin past the contest's own end before the instance gives up on it.</summary>
    private const int SafetySeconds = 120;

    /// <summary>The contest with this id (null = neither an Arena field nor a Competitive Raid dungeon).</summary>
    public static InstanceDef? Build(GameTables data, int contestId)
    {
        if (data.Table(ArenaTable).Find("BattleFieldId", contestId) is { } field)
        {
            return Arena(data, field);
        }

        return data.Table(CompeteRaidTable).Find("DungeonId", contestId) is { } raid ? CompeteRaid(data, raid) : null;
    }

    /// <summary>Contest stage -> contest id (BattleFieldId / DungeonId).</summary>
    public static IEnumerable<(int StageId, int DungeonId)> Stages(GameTables data)
    {
        var fields = data.Table(ArenaTable).Rows.Select(row => (row.Int("StageId"), row.Int("BattleFieldId")));
        var raids = data.Table(CompeteRaidTable).Rows.Select(row => (row.Int("Stage_ID"), row.Int("DungeonId")));

        return fields.Concat(raids).Where(pair => pair.Item1 > 0);
    }

    /// <summary>INSTANCE_DUNGEON_SETTING Timer1Time..Timer4Time of a stage, in seconds (0 when unset).</summary>
    public static int[] Timers(GameTables data, int stageId)
    {
        var setting = data.Table("INSTANCE_DUNGEON_SETTING").Find("StageId", stageId);

        return Enumerable.Range(1, TimerCount)
            .Select(index => (int)((setting?.Long($"Timer{index}Time") ?? 0) / MillisecondsPerSecond))
            .ToArray();
    }

    private static InstanceDef Arena(GameTables data, CsvRow row)
    {
        var stageId = row.Int("StageId");
        var closing = Timers(data, stageId)[TimerCount - 1];
        var length = row.Int("BattleTime") + closing + SafetySeconds;

        return Contest(row, row.Int("BattleFieldId"), stageId, InstanceKind.Arena, length, []);
    }

    private static InstanceDef CompeteRaid(GameTables data, CsvRow row)
    {
        var stageId = row.Int("Stage_ID");
        var length = Timers(data, stageId).Sum() + SafetySeconds;
        var costs = Enumerable.Range(1, 2)
            .Select(slot => (row.Int($"RewardCost{slot:00}Id"), row.Long($"RewardCost{slot:00}Count")))
            .Where(cost => cost.Item1 > 0 && cost.Item2 > 0)
            .ToList();

        return Contest(row, row.Int("DungeonId"), stageId, InstanceKind.CompeteRaid, length, costs);
    }

    private static InstanceDef Contest(
        CsvRow row,
        int contestId,
        int stageId,
        InstanceKind kind,
        int lengthSeconds,
        IReadOnlyList<(int CostId, long Count)> rewardCosts)
    {
        return new InstanceDef(
            contestId,
            stageId,
            kind,
            row.Int("EnterLevel"),
            row.Int("NeedEnterType"),
            row.Long("NeedEnterTypeSub"),
            Math.Max(1, row.Int("NeedEnterCount")),
            0,
            0,
            0,
            lengthSeconds,
            0,
            InstanceClearCondition.BossKill,
            [],
            [],
            row.Long("RewardExp"),
            rewardCosts,
            [],
            row);
    }
}
