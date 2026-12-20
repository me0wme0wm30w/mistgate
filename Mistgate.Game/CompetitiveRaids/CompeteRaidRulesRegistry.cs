using System.Collections.Concurrent;
using System.Globalization;
using Mistgate.Config;
using Mistgate.Game.Instances;
using Mistgate.Game.Warp;
using Mistgate.GameData;

namespace Mistgate.Game.CompetitiveRaids;

/// <summary>
/// The Competitive Raids of COMPETE_DUNGEON_INFO (<see cref="CompeteRaidDef"/>): Durcas Subjugation (Clash Type) and the
/// Magic Square Suppression Operation (Tactical Type), opened in turn by their weekly schedule (ScheduleLoopWeek,
/// ScheduleLoopStart, ScheduleActiveDay) on the content clock (UTC + ServerConfig.ContentClockUtcOffsetHours). The boss
/// of a raid is the monster whose death drops the raid's reward boxes (its MONSTER_AI drop-reward-box action names the
/// raid's DROP_REWARD_BOX_TYPE_PIE group, keyed by DungeonId); it appears at the centre of that group's drop spots
/// (DROP_REWARD_BOX_POSITION), where its boxes fall.
/// </summary>
public sealed class CompeteRaidRulesRegistry(GameTables data, ServerConfig config)
{
    private const int DropRewardBoxAction = 26;
    private const int AiActionSlots = 4;
    private const int TeamSeats = 15;
    private const int WaitTimer = 0, FightTimer = 1, RewardTimer = 2, ClosingTimer = 3;

    private readonly ConcurrentDictionary<int, CompeteRaidDef?> _raids = new();

    /// <summary>The raid with this DungeonId (null = not a Competitive Raid).</summary>
    public CompeteRaidDef? Find(int dungeonId) => _raids.GetOrAdd(dungeonId, Load);

    public bool IsRaid(int dungeonId) => Find(dungeonId) is not null;

    /// <summary>Now on the content clock the schedules are written in.</summary>
    public DateTime ContentNow(DateTime utcNow) => utcNow.AddHours(config.ContentClockUtcOffsetHours);

    private CompeteRaidDef? Load(int dungeonId)
    {
        if (data.Table(ContestInstanceDefs.CompeteRaidTable).Find("DungeonId", dungeonId) is not { } row)
        {
            return null;
        }

        var stageId = row.Int("Stage_ID");
        var timers = ContestInstanceDefs.Timers(data, stageId);
        var (bossId, bossSpot) = Boss(dungeonId);

        return new CompeteRaidDef(
            dungeonId,
            stageId,
            row.Int("MinPerson"),
            row.Long("ConditionReqCombatPoint"),
            row.Int("ScheduleLoopWeek"),
            ParseDate(row["ScheduleLoopStart"]),
            row.Int("ScheduleActiveDay"),
            timers[WaitTimer],
            timers[FightTimer],
            timers[RewardTimer],
            timers[ClosingTimer],
            row.Long("RewardExp"),
            Costs(row),
            Ids(row, "WinDropID", 2),
            Ids(row, "LoseDropID", 2),
            Ids(row, "PositionLocationA", TeamSeats, padded: false),
            Ids(row, "PositionLocationB", TeamSeats, padded: false),
            bossId,
            bossSpot);
    }

    /// <summary>The raid's boss and where it appears.</summary>
    private (int BossId, float[] Spot) Boss(int dungeonId)
    {
        var pie = data.Table("DROP_REWARD_BOX_TYPE_PIE").Find("PieTypeRewardBoxGroupId", dungeonId);
        var pieGroup = pie?.Int("PieTypeRewardBoxGroupId") ?? 0;

        var dropAis = data.Table("MONSTER_AI").Rows
            .Where(ai => Enumerable.Range(1, AiActionSlots).Any(slot =>
                ai.Int($"AiActionType_{slot}") == DropRewardBoxAction && ai.Int($"AiActionValue{slot}_2") == pieGroup))
            .Select(ai => ai.Int("AiIndex"))
            .ToHashSet();

        var bossId = pieGroup == 0
            ? 0
            : data.Table("MONSTER").Rows
                .Where(monster => dropAis.Contains(monster.Int("AiIndex")))
                .Select(monster => monster.Int("MonsterId"))
                .FirstOrDefault();

        var spots = data.Table("DROP_REWARD_BOX_POSITION")
            .Where("DropPositionGroupId", pie?.Int("DropPositionGroupId") ?? 0)
            .Select(spot => WarpService.ParseXyz(spot["Position"]))
            .Where(spot => spot.Length >= 3)
            .ToList();

        float[] centre = spots.Count == 0
            ? [0, 0, 0]
            : [spots.Average(spot => spot[0]), spots.Average(spot => spot[1]), spots.Average(spot => spot[2])];

        return (bossId, centre);
    }

    private static List<(int, long)> Costs(CsvRow row)
    {
        return Enumerable.Range(1, 2)
            .Select(slot => (row.Int($"RewardCost{slot:00}Id"), row.Long($"RewardCost{slot:00}Count")))
            .Where(cost => cost.Item1 > 0 && cost.Item2 > 0)
            .ToList();
    }

    private static List<int> Ids(CsvRow row, string prefix, int count, bool padded = true)
    {
        return Enumerable.Range(1, count)
            .Select(slot => row.Int(padded ? $"{prefix}{slot:00}" : $"{prefix}{slot}"))
            .Where(id => id > 0)
            .ToList();
    }

    private static DateTime ParseDate(string text)
    {
        var parsed = DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date);

        return parsed ? date.Date : DateTime.UnixEpoch;
    }
}
