using Mistgate.Admin.Audit;
using Mistgate.Admin.Outcomes;
using Mistgate.Admin.Players;
using Mistgate.Game.Bosses;

namespace Mistgate.Admin.WorldEvents;

/// <summary>
/// World / event bosses in the admin panel: the schedules with the bosses up now, and the operator's force-spawn (an
/// appearance starting now) and despawn. The boss clock runs on this node: in a cluster, use the node hosting the
/// world (or the cross-server content for shared stages).
/// </summary>
public sealed class AdminWorldBossService(
    BossScheduleRegistry schedules,
    WorldBossSpawnRegistry spawns,
    AdminAuditService audit)
{
    public IReadOnlyList<AdminBossScheduleView> List()
    {
        var clockNow = schedules.ClockOf(DateTime.UtcNow);

        return schedules.Placed.Select(schedule => View(schedule, clockNow)).ToList();
    }

    public async Task<AdminOutcome<AdminActionResult>> SpawnAsync(int timelineId, string actor)
    {
        if (Find(timelineId) is not { } schedule)
        {
            return AdminOutcome<AdminActionResult>.NotFound("no such boss schedule");
        }

        var placed = await spawns.ForceAppearAsync(schedule, DateTime.UtcNow);
        await audit.WriteAsync(actor, AdminActions.BossSpawn, $"boss:{timelineId}", details: $"{placed} placed");

        return placed > 0
            ? AdminOutcome<AdminActionResult>.Ok(new AdminActionResult($"{placed} placed"))
            : AdminOutcome<AdminActionResult>.Conflict("the boss is already up (or has no place) in every zone");
    }

    public async Task<AdminOutcome<AdminActionResult>> DespawnAsync(int timelineId, string actor)
    {
        if (Find(timelineId) is null)
        {
            return AdminOutcome<AdminActionResult>.NotFound("no such boss schedule");
        }

        var removed = await spawns.DismissAsync(timelineId);
        await audit.WriteAsync(actor, AdminActions.BossDespawn, $"boss:{timelineId}", details: $"{removed} removed");

        return AdminOutcome<AdminActionResult>.Ok(new AdminActionResult($"{removed} removed"));
    }

    private BossSchedule? Find(int timelineId) =>
        schedules.Placed.FirstOrDefault(schedule => schedule.TimelineId == timelineId);

    private AdminBossScheduleView View(BossSchedule schedule, DateTime clockNow)
    {
        var live = spawns.Live
            .Where(boss => boss.Alive && boss.Schedule.TimelineId == schedule.TimelineId)
            .Select(boss => new AdminLiveBossView(
                boss.Zone.Uid,
                boss.Zone.WorldId,
                boss.Monster.Uid,
                boss.Monster.Hp,
                boss.Monster.MaxHp,
                boss.LeavesAt))
            .ToList();

        var next = schedule.NextStart(clockNow);

        return new AdminBossScheduleView(
            schedule.TimelineId,
            schedule.TimelineType,
            schedule.BossId,
            schedule.StageId,
            schedule.StartTime.ToString(@"hh\:mm"),
            schedule.Days.Order().ToList(),
            schedule.LifetimeSeconds,
            schedule.SpawnChance,
            next is { } start ? schedules.UtcOf(start) : null,
            live);
    }
}
