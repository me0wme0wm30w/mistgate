using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Mistgate.Game.Cluster;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Runtime;
using Mistgate.Game.World;
using Mistgate.Game.WorldServers;

namespace Mistgate.Game.Bosses;

/// <summary>
/// The world / event boss clock: when an appearance of a schedule (<see cref="BossScheduleRegistry.Placed"/>) begins,
/// its boss is placed in the stage's zone of every world this node hosts (once for a cross-server stage) and announced
/// (<see cref="BossAnnouncements"/>). Each appearance is handled once per zone: it is skipped when the same boss is
/// still up there or its spawn chance fails. A boss still alive when its appearance ends leaves (its live
/// contribution goes with it); a killed one is announced gone and its body removed once cleared. A server that starts
/// during an appearance still places the boss.
/// Restart: snapshot; a boss killed (or gone) in the current appearance stays gone, a boss alive at the restart is
/// placed again with its health and contributions if its appearance is still running.
/// </summary>
public sealed class WorldBossSpawnRegistry(
    BossScheduleRegistry schedules,
    MonsterAiRegistry monsters,
    WorldService world,
    WorldRegistry worlds,
    ClusterTopologyRegistry topology,
    TimeProvider time,
    ILogger<WorldBossSpawnRegistry> log) : ISnapshotState<WorldBossSnapshot>
{
    private static readonly TimeSpan TickInterval = TimeSpan.FromSeconds(5);

    private readonly ConcurrentDictionary<ulong, ScheduledBoss> _live = new();
    private readonly ConcurrentDictionary<(int TimelineId, long ZoneUid), DateTime> _handled = new();
    private readonly SemaphoreSlim _tickLock = new(1, 1);
    private readonly ConcurrentDictionary<int, bool> _unplaceable = new();

    private int _started;

    public string StateKey => "bosses.world";

    /// <summary>Scheduled bosses currently placed, alive or awaiting their body clean-up.</summary>
    public IEnumerable<ScheduledBoss> Live => _live.Values;

    /// <summary>The living boss of a schedule in a zone, if it is up.</summary>
    public ScheduledBoss? Alive(int timelineId, long zoneUid) =>
        _live.Values.FirstOrDefault(boss => boss.Alive && boss.Schedule.TimelineId == timelineId && boss.Zone.Uid == zoneUid);

    /// <summary>The scheduled boss behind a monster, if it is one.</summary>
    public ScheduledBoss? Of(ulong monsterUid) => _live.GetValueOrDefault(monsterUid);

    /// <summary>Start the clock (idempotent); the host starts it at boot.</summary>
    public void Start()
    {
        if (Interlocked.Exchange(ref _started, 1) == 1)
        {
            return;
        }

        _ = Task.Run(RunAsync);
    }

    private async Task RunAsync()
    {
        using var timer = new PeriodicTimer(TickInterval, time);

        do
        {
            try
            {
                await TickAsync(DateTime.UtcNow);
            }
            catch (Exception exception)
            {
                log.LogWarning(exception, "world boss: tick failed");
            }
        }
        while (await timer.WaitForNextTickAsync());
    }

    /// <summary>One clock step: ended bosses first, then the appearances that are due.</summary>
    public async Task TickAsync(DateTime utcNow)
    {
        await _tickLock.WaitAsync();

        try
        {
            await EndDueAsync(utcNow);

            foreach (var schedule in schedules.Placed)
            {
                await AppearDueAsync(schedule, utcNow);
            }
        }
        finally
        {
            _tickLock.Release();
        }
    }

    /// <summary>Places the schedule's boss in its zones when one of its appearances is under way and not handled yet.</summary>
    public async Task AppearDueAsync(BossSchedule schedule, DateTime utcNow)
    {
        var clockNow = schedules.ClockOf(utcNow);
        if (schedule.LatestStart(clockNow) is not { } start || !schedule.IsOpen(start, clockNow))
        {
            return;
        }

        foreach (var zone in ZonesOf(schedule.StageId))
        {
            var key = (schedule.TimelineId, zone.Uid);
            if (_handled.TryGetValue(key, out var handled) && handled == start)
            {
                continue;
            }

            _handled[key] = start;

            if (IsUp(schedule.BossId, zone) || Random.Shared.Next(BossSchedule.ChanceScale) >= schedule.SpawnChance)
            {
                continue;
            }

            await PlaceAsync(schedule, zone, start);
        }
    }

    /// <summary>
    /// Operator: an appearance of the schedule's boss starting now, of its normal length, in every zone it appears in
    /// where it is not already up. Returns how many bosses were placed.
    /// </summary>
    public async Task<int> ForceAppearAsync(BossSchedule schedule, DateTime utcNow)
    {
        await _tickLock.WaitAsync();

        try
        {
            var placed = 0;
            var start = schedules.ClockOf(utcNow);

            foreach (var zone in ZonesOf(schedule.StageId).Where(zone => !IsUp(schedule.BossId, zone)))
            {
                if (await PlaceAsync(schedule, zone, start) is not null)
                {
                    placed++;
                }
            }

            return placed;
        }
        finally
        {
            _tickLock.Release();
        }
    }

    /// <summary>Operator: the living bosses of a schedule leave now, as at the end of their appearance. Returns how many.</summary>
    public async Task<int> DismissAsync(int timelineId)
    {
        await _tickLock.WaitAsync();

        try
        {
            var leaving = _live.Values
                .Where(boss => boss.Alive && boss.Schedule.TimelineId == timelineId)
                .ToList();

            foreach (var boss in leaving)
            {
                log.LogInformation("world boss: {Boss} dismissed from zone {Zone}", boss.Schedule.BossId, boss.Zone.Uid);
                await monsters.DespawnAsync(boss.Zone, boss.Monster.Uid);
                await FinishAsync(boss);
            }

            return leaving.Count;
        }
        finally
        {
            _tickLock.Release();
        }
    }

    private async Task<MonsterEntity?> PlaceAsync(BossSchedule schedule, Zone zone, DateTime start)
    {
        if (schedules.SpawnPointOf(schedule) is not { } point)
        {
            if (_unplaceable.TryAdd(schedule.TimelineId, true))
            {
                log.LogInformation("world boss: no place for boss {Boss} on stage {Stage}", schedule.BossId, schedule.StageId);
            }

            return null;
        }

        if (await monsters.SpawnAsync(zone, point) is not { } monster)
        {
            return null;
        }

        var leavesAt = schedule.EndOf(start) is { } end ? schedules.UtcOf(end) : (DateTime?)null;
        var boss = new ScheduledBoss { Schedule = schedule, Zone = zone, Monster = monster, LeavesAt = leavesAt };
        _live[monster.Uid] = boss;

        log.LogInformation("world boss: {Boss} appeared in zone {Zone}", schedule.BossId, zone.Uid);
        await BossAnnouncements.AppearedAsync(world, boss);

        return monster;
    }

    public WorldBossSnapshot Capture()
    {
        var alive = _live.Values
            .Where(boss => boss.Alive)
            .Select(boss => new SavedWorldBoss(
                boss.Schedule.TimelineId,
                boss.Zone.Uid,
                _handled.GetValueOrDefault((boss.Schedule.TimelineId, boss.Zone.Uid)),
                MonsterProgress.Of(boss.Monster)))
            .ToList();

        var handled = _handled
            .Where(entry => !alive.Any(boss => boss.TimelineId == entry.Key.TimelineId && boss.ZoneUid == entry.Key.ZoneUid))
            .Select(entry => (entry.Key.TimelineId, entry.Key.ZoneUid, entry.Value))
            .ToList();

        return new WorldBossSnapshot(handled, alive);
    }

    public async Task RestoreAsync(WorldBossSnapshot snapshot)
    {
        await _tickLock.WaitAsync();

        try
        {
            foreach (var (timelineId, zoneUid, start) in snapshot.Handled)
            {
                _handled[(timelineId, zoneUid)] = start;
            }

            foreach (var saved in snapshot.Alive)
            {
                await PlaceAgainAsync(saved, DateTime.UtcNow);
            }
        }
        finally
        {
            _tickLock.Release();
        }
    }

    /// <summary>A boss alive at the restart comes back as it was, while its appearance is still running.</summary>
    private async Task PlaceAgainAsync(SavedWorldBoss saved, DateTime utcNow)
    {
        var schedule = schedules.Placed.FirstOrDefault(candidate => candidate.TimelineId == saved.TimelineId);
        var clockNow = schedules.ClockOf(utcNow);
        if (schedule is null || schedule.LatestStart(clockNow) != saved.Start || !schedule.IsOpen(saved.Start, clockNow))
        {
            return;
        }

        var zone = ZonesOf(schedule.StageId).FirstOrDefault(candidate => candidate.Uid == saved.ZoneUid);
        if (zone is null || IsUp(schedule.BossId, zone))
        {
            return;
        }

        _handled[(schedule.TimelineId, zone.Uid)] = saved.Start;

        if (await PlaceAsync(schedule, zone, saved.Start) is { } monster)
        {
            saved.Progress.ApplyTo(monster);
        }
    }

    /// <summary>Killed bosses are announced gone (body removed once cleared); bosses past their time leave.</summary>
    public async Task EndDueAsync(DateTime utcNow)
    {
        foreach (var boss in _live.Values.ToList())
        {
            var monster = boss.Monster;

            if (!boss.Zone.Monsters.ContainsKey(monster.Uid))
            {
                await FinishAsync(boss);
                continue;
            }

            if (monster.Dead)
            {
                await FinishAsync(boss, removeBody: monster.Despawned);
                continue;
            }

            if (boss.LeavesAt is { } leavesAt && utcNow >= leavesAt)
            {
                log.LogInformation("world boss: {Boss} left zone {Zone}", boss.Schedule.BossId, boss.Zone.Uid);
                await monsters.DespawnAsync(boss.Zone, monster.Uid);
                await FinishAsync(boss);
            }
        }
    }

    private async Task FinishAsync(ScheduledBoss boss, bool removeBody = true)
    {
        if (!boss.Ended)
        {
            boss.Ended = true;
            await BossAnnouncements.EndedAsync(world, boss);
        }

        if (removeBody)
        {
            boss.Zone.Monsters.TryRemove(boss.Monster.Uid, out _);
            _live.TryRemove(boss.Monster.Uid, out _);
        }
    }

    /// <summary>The boss is already up in the zone (placed by a schedule or otherwise).</summary>
    private static bool IsUp(int bossId, Zone zone) =>
        zone.Monsters.Values.Any(monster => monster.MonsterId == bossId && !monster.Dead && !monster.Despawned);

    /// <summary>The stage's zone on every world this node hosts; one shared zone for a cross-server stage.</summary>
    private IEnumerable<Zone> ZonesOf(int stageId)
    {
        if (worlds.IsCrossServerStage(stageId))
        {
            return topology.HostsCrossServer ? [world.ZoneFor(0, stageId)] : [];
        }

        return worlds.All
            .Where(settings => topology.HostsWorld(settings.Id))
            .Select(settings => world.ZoneFor(settings.Id, stageId))
            .DistinctBy(zone => zone.Uid)
            .ToList();
    }
}
