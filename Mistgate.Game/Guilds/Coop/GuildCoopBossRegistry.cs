using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Runtime;
using Mistgate.Game.World;

namespace Mistgate.Game.Guilds.Coop;

/// <summary>
/// The coop bosses guilds have summoned. A guild has at most one at a time. A boss still alive when its time is up
/// leaves (<see cref="GuildCoopBossService.LeaveAsync"/>); a killed boss's body is removed once it has cleared. The
/// check runs on a five-second timer started by the first summon.
/// Restart: snapshot; a boss still up stands again at its marker with its health, damage and departure time (the
/// guild's summon is not lost); one whose time ran out while the server was down is gone.
/// </summary>
public sealed class GuildCoopBossRegistry(
    IServiceScopeFactory scopes,
    MonsterAiRegistry monsters,
    GuildCoopMissionRegistry missions,
    WorldService world,
    TimeProvider time,
    ILogger<GuildCoopBossRegistry> log) : ISnapshotState<List<SavedCoopBoss>>
{
    private static readonly TimeSpan TickInterval = TimeSpan.FromSeconds(5);

    private readonly ConcurrentDictionary<ulong, CoopBossFight> _fights = new();

    private int _started;

    public string StateKey => "guilds.coop-bosses";

    public IEnumerable<CoopBossFight> Fights => _fights.Values;

    /// <summary>The fight behind a monster, if it is a summoned coop boss.</summary>
    public CoopBossFight? Of(ulong monsterUid) => _fights.GetValueOrDefault(monsterUid);

    /// <summary>The guild's summoned boss that is still up.</summary>
    public CoopBossFight? OfGuild(long guildId) =>
        _fights.Values.FirstOrDefault(fight => fight.GuildId == guildId && !fight.Ended);

    public void Add(CoopBossFight fight)
    {
        _fights[fight.Monster.Uid] = fight;
        Start();
    }

    public List<SavedCoopBoss> Capture()
    {
        return _fights.Values
            .Where(fight => !fight.Ended && !fight.Monster.Dead)
            .Select(fight => new SavedCoopBoss(
                fight.GuildId,
                fight.Boss.GroupId,
                ZoneRef.Of(fight.Zone),
                fight.LeavesAt,
                MonsterProgress.Of(fight.Monster)))
            .ToList();
    }

    public async Task RestoreAsync(List<SavedCoopBoss> snapshot)
    {
        foreach (var saved in snapshot.Where(saved => saved.LeavesAt > DateTime.UtcNow))
        {
            if (missions.Boss(saved.GroupId) is not { } boss || saved.Zone.Resolve(world) is not { } zone)
            {
                continue;
            }

            if (await monsters.SpawnAsync(zone, boss.SpawnPoint(zone.StageId)) is not { } monster)
            {
                continue;
            }

            saved.Progress.ApplyTo(monster);
            Add(new CoopBossFight { GuildId = saved.GuildId, Boss = boss, Zone = zone, Monster = monster, LeavesAt = saved.LeavesAt });
        }
    }

    /// <summary>One check: bosses past their time leave, cleared bodies go.</summary>
    public async Task TickAsync(DateTime utcNow)
    {
        foreach (var fight in _fights.Values.ToList())
        {
            if (fight.Monster.Dead || !fight.Zone.Monsters.ContainsKey(fight.Monster.Uid))
            {
                await RemoveBodyAsync(fight);
                continue;
            }

            if (!fight.Ended && utcNow >= fight.LeavesAt)
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<GuildCoopBossService>().LeaveAsync(fight);
                _fights.TryRemove(fight.Monster.Uid, out _);
            }
        }
    }

    private async Task RemoveBodyAsync(CoopBossFight fight)
    {
        if (!fight.Monster.Despawned && fight.Zone.Monsters.ContainsKey(fight.Monster.Uid))
        {
            return;
        }

        await monsters.DespawnAsync(fight.Zone, fight.Monster.Uid);
        _fights.TryRemove(fight.Monster.Uid, out _);
    }

    private void Start()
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
        while (await timer.WaitForNextTickAsync())
        {
            try
            {
                await TickAsync(DateTime.UtcNow);
            }
            catch (Exception exception)
            {
                log.LogWarning(exception, "coop boss: tick failed");
            }
        }
    }
}
