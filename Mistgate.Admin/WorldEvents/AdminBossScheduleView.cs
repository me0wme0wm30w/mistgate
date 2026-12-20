namespace Mistgate.Admin.WorldEvents;

/// <summary>
/// One world / event boss schedule (EVENT_TIMELINE): boss and stage, start time in the content clock, weekdays,
/// how long an appearance lasts (0 = until killed), spawn chance (of 10000), the next start (UTC) and the bosses up now.
/// </summary>
public sealed record AdminBossScheduleView(
    int TimelineId,
    int TimelineType,
    int BossId,
    int StageId,
    string StartTime,
    IReadOnlyList<DayOfWeek> Days,
    int LifetimeSeconds,
    int SpawnChance,
    DateTime? NextStartUtc,
    IReadOnlyList<AdminLiveBossView> Live);
