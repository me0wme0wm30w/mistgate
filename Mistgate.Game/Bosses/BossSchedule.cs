using Mistgate.GameData;

namespace Mistgate.Game.Bosses;

/// <summary>
/// One EVENT_TIMELINE boss row. The boss appears every allowed weekday (GenSun..GenSat when WeekCheck is set, else
/// daily) at StartHH:StartMI in the content clock with a MonsterSpawnChance / 10000 chance. It stays DeleteDelayTime
/// seconds (until EndHH:EndMI when an end is set), or until it is killed when neither is set.
/// </summary>
public sealed record BossSchedule(
    int TimelineId,
    int TimelineType,
    int GroupId,
    int BossId,
    int StageId,
    int PosId,
    TimeSpan StartTime,
    IReadOnlySet<DayOfWeek> Days,
    int LifetimeSeconds,
    int SpawnChance,
    BossAlarm? Alarm)
{
    public const int ChanceScale = 10000;

    private const int DaysSearched = 8;

    private static readonly string[] DayColumns = ["GenSun", "GenMon", "GenTue", "GenWed", "GenThu", "GenFri", "GenSat"];

    public static BossSchedule From(CsvRow row)
    {
        var start = new TimeSpan(Math.Clamp(row.Int("StartHH"), 0, 23), Math.Clamp(row.Int("StartMI"), 0, 59), 0);
        var end = new TimeSpan(Math.Clamp(row.Int("EndHH"), 0, 23), Math.Clamp(row.Int("EndMI"), 0, 59), 0);

        var lifetime = row.Int("DeleteDelayTime");
        if (lifetime <= 0 && end != TimeSpan.Zero)
        {
            var span = end > start ? end - start : end - start + TimeSpan.FromDays(1);
            lifetime = (int)span.TotalSeconds;
        }

        var days = Enum.GetValues<DayOfWeek>()
            .Where(day => row.Int("WeekCheck") == 0 || row.Int(DayColumns[(int)day]) > 0)
            .ToHashSet();

        var alarm = row.Int("AlarmMessage") > 0
            ? new BossAlarm(
                row.Int("AlarmRangeValue"),
                row.Int("AlarmWidget_Message1"),
                row.Int("AlarmWidget_Message2"),
                row.Int("AlarmWidget") > 0 ? row.Int("AlarmWidget_Message3") : 0)
            : null;

        return new BossSchedule(
            row.Int("TimelineID"),
            row.Int("TimelineType"),
            row.Int("TimelineGroupID"),
            (int)row.Long("SpawnBossID"),
            (int)row.Long("SpawnBossStage"),
            (int)row.Long("SpawnBossPosID"),
            start,
            days,
            Math.Max(0, lifetime),
            row.Int("MonsterSpawnChance") is > 0 and var chance ? chance : ChanceScale,
            alarm);
    }

    /// <summary>The latest appearance at or before <paramref name="clockNow"/> (content clock); null = none this week.</summary>
    public DateTime? LatestStart(DateTime clockNow)
    {
        return Enumerable.Range(0, DaysSearched)
            .Select(daysBack => clockNow.Date.AddDays(-daysBack) + StartTime)
            .Where(start => start <= clockNow && Days.Contains(start.DayOfWeek))
            .Cast<DateTime?>()
            .FirstOrDefault();
    }

    /// <summary>The next appearance after <paramref name="clockNow"/> (content clock); null = no allowed weekday.</summary>
    public DateTime? NextStart(DateTime clockNow)
    {
        return Enumerable.Range(0, DaysSearched)
            .Select(daysAhead => clockNow.Date.AddDays(daysAhead) + StartTime)
            .Where(start => start > clockNow && Days.Contains(start.DayOfWeek))
            .Cast<DateTime?>()
            .FirstOrDefault();
    }

    /// <summary>When an appearance that began at <paramref name="start"/> leaves; null = it stays until killed.</summary>
    public DateTime? EndOf(DateTime start) => LifetimeSeconds > 0 ? start.AddSeconds(LifetimeSeconds) : null;

    /// <summary>An appearance that began at <paramref name="start"/> is still due at <paramref name="clockNow"/>.</summary>
    public bool IsOpen(DateTime start, DateTime clockNow) => EndOf(start) is not { } end || clockNow < end;
}
