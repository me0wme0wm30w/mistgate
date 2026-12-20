using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.Bosses;

/// <summary>
/// World / event boss state as players see it, from the live schedule (<see cref="WorldBossSpawnRegistry"/>): a
/// schedule is running while its boss is alive in the asking player's zone for the boss stage (the zone of its world),
/// with the seconds left before it leaves (0 when it stays until killed); otherwise the seconds until its next
/// appearance. Zones and player counts come from <see cref="WorldService"/>. Contribution rankings and boss rewards
/// build on it (<see cref="BossContributionService"/>, <see cref="BossRewardService"/>).
/// </summary>
public sealed class WorldBossService(BossScheduleRegistry schedules, WorldBossSpawnRegistry spawns, WorldService world)
{
    public IReadOnlyList<BossSchedule> BossTimelines => schedules.All;

    public bool IsEventBoss(int monsterId) => schedules.IsEventBoss(monsterId);

    /// <summary>EVENT_TIMELINE TimelineType of the boss's schedule (0 when it has none).</summary>
    public int BossType(int monsterId) =>
        schedules.All.FirstOrDefault(schedule => schedule.BossId == monsterId)?.TimelineType ?? 0;

    /// <summary>When a scheduled boss leaves if it is not killed (UTC); null = it stays until killed or is not scheduled.</summary>
    public DateTime? LeavesAt(MonsterEntity monster) => spawns.Of(monster.Uid)?.LeavesAt;

    /// <summary>A schedule's state in the zone the asking player sees for its stage.</summary>
    public BossWindow State(BossSchedule schedule, long characterId) =>
        State(schedule, ZoneUidFor(characterId, schedule.StageId), DateTime.UtcNow);

    public BossWindow State(BossSchedule schedule, long zoneUid, DateTime utcNow)
    {
        if (spawns.Alive(schedule.TimelineId, zoneUid) is { } boss)
        {
            var left = boss.LeavesAt is { } leavesAt ? Math.Max(0, (long)(leavesAt - utcNow).TotalSeconds) : 0;

            return new BossWindow(schedule, true, left);
        }

        var clockNow = schedules.ClockOf(utcNow);
        var untilNext = schedule.NextStart(clockNow) is { } next ? (long)(next - clockNow).TotalSeconds : 0;

        return new BossWindow(schedule, false, untilNext);
    }

    public List<BossWindow> Running(long characterId) =>
        BossTimelines.Select(schedule => State(schedule, characterId)).Where(window => window.Running).ToList();

    public IEnumerable<uint> SpawnedBossIds(long characterId) =>
        Running(characterId).Select(window => (uint)window.Schedule.BossId).Distinct();

    public List<_boss_event_info> BossInfos(int bossType, long characterId)
    {
        var windows = BossTimelines
            .Where(schedule => bossType == 0 || schedule.TimelineType == bossType || schedule.GroupId == bossType)
            .Select(schedule => State(schedule, characterId));

        // One entry per boss: a running window first, else the one that comes soonest.
        var perBoss = windows
            .GroupBy(window => window.Schedule.BossId)
            .Select(boss => boss.OrderByDescending(window => window.Running).ThenBy(window => window.Remaining).First());

        return perBoss
            .Select(window => new _boss_event_info
            {
                EventBossId = window.Schedule.BossId,
                EventState = window.Running ? 1 : 0,
                EventRemainingTime = window.Remaining,
            })
            .ToList();
    }

    public (int State, List<_world_boss_zone_info> Zones) BossZones(int bossId, long characterId)
    {
        var zones = BossTimelines
            .Where(schedule => schedule.BossId == bossId && schedule.StageId > 0)
            .GroupBy(schedule => schedule.StageId)
            .Select(stage => ZoneInfo(stage.Key, stage.Any(schedule => State(schedule, characterId).Running), characterId))
            .ToList();

        return (zones.Any(zone => zone.ZoneState == 1) ? 1 : 0, zones);
    }

    private _world_boss_zone_info ZoneInfo(int stageId, bool running, long characterId)
    {
        var zone = world.FindZone(ZoneUidFor(characterId, stageId));

        return new _world_boss_zone_info
        {
            ZoneUnique = (ulong)ZoneUidFor(characterId, stageId),
            ChannelId = 1,
            CurrUsers = zone?.Players.Count ?? 0,
            ZoneState = running ? 1 : 0,
            InPartyMember = false,
        };
    }

    /// <summary>The zone of a stage on the asking player's world (the default world when it is not online).</summary>
    private long ZoneUidFor(long characterId, int stageId) =>
        world.ZoneUidOf(world.Find(characterId)?.PlayWorldId ?? 0, stageId);
}
