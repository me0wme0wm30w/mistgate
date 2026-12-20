using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.GuildWars.Battlefields;

/// <summary>
/// Running watcher traces (siege and sabuk): every second the commander gets the traced fighter's position
/// (GAME_CLIENT_NTF_SIEGE_WATCHER_TRACE_USER). A trace ends with a last update when the fighter dies (dead status), leaves
/// the battlefield or the battle is over (no status), when the commander stops it, or when the commander goes offline.
/// Restart: transient; commanders start their traces again.
/// </summary>
public sealed class GuildWarWatcherRegistry(
    GuildWarRegistry wars,
    WorldService world,
    TimeProvider time,
    ILogger<GuildWarWatcherRegistry> log)
{
    public const int StatusGone = 0;
    public const int StatusAlive = 1;
    public const int StatusDead = 2;

    private static readonly TimeSpan TickInterval = TimeSpan.FromSeconds(1);

    // commander -> traced fighter on a battlefield
    private readonly ConcurrentDictionary<long, (long TargetId, long BattleId)> _traces = new();
    private readonly SemaphoreSlim _tickLock = new(1, 1);
    private int _started;

    /// <summary>The fighter a commander traces, if any.</summary>
    public long? TargetOf(long watcherId) => _traces.TryGetValue(watcherId, out var trace) ? trace.TargetId : null;

    /// <summary>Start (or switch) a commander's trace.</summary>
    public void Track(long watcherId, long targetId, GuildWarBattle battle) => _traces[watcherId] = (targetId, battle.Id);

    /// <summary>Start the clock (idempotent; started by the first trace).</summary>
    public void Start()
    {
        if (Interlocked.Exchange(ref _started, 1) == 0)
        {
            _ = Task.Run(RunAsync);
        }
    }

    public void Stop(long watcherId) => _traces.TryRemove(watcherId, out _);

    private async Task RunAsync()
    {
        using var timer = new PeriodicTimer(TickInterval, time);

        while (await timer.WaitForNextTickAsync())
        {
            try
            {
                await TickAsync();
            }
            catch (Exception exception)
            {
                log.LogWarning(exception, "watcher trace: tick failed");
            }
        }
    }

    /// <summary>One clock step: an update to every tracing commander, ending the traces that are over.</summary>
    public async Task TickAsync()
    {
        if (!await _tickLock.WaitAsync(0))
        {
            return;
        }

        try
        {
            foreach (var trace in _traces.ToList())
            {
                await StepAsync(trace);
            }
        }
        finally
        {
            _tickLock.Release();
        }
    }

    /// <summary>One update of <paramref name="trace"/>; ending it leaves alone a trace the commander switched to meanwhile.</summary>
    private async Task StepAsync(KeyValuePair<long, (long TargetId, long BattleId)> trace)
    {
        var watcherId = trace.Key;
        if (world.Find(watcherId) is null)
        {
            _traces.TryRemove(trace);
            return;
        }

        var info = Update(trace.Value.TargetId, trace.Value.BattleId);
        if (info.TraceUserStatus != StatusAlive)
        {
            _traces.TryRemove(trace);
        }

        var notice = new GAME_CLIENT_NTF_SIEGE_WATCHER_TRACE_USER { SiegeWatcherTraceUserInfo = info };
        await world.SendToAsync(watcherId, PacketType.GameClientNtfSiegeWatcherTraceUser, notice);
    }

    /// <summary>Where the traced fighter is now, or why the trace is over.</summary>
    private _siege_watcher_trace_user_info Update(long targetId, long battleId)
    {
        var info = new _siege_watcher_trace_user_info { UserUid = (ulong)targetId, TraceUserStatus = StatusGone };

        var battle = wars.Find(battleId);
        var running = battle is { Phase: GuildWarPhase.Ready or GuildWarPhase.Battle };
        if (!running || !battle!.Zone.Players.TryGetValue(targetId, out var target))
        {
            return info;
        }

        info.CurPos = target.Position;
        info.TraceUserStatus = target.Hp > 0 ? StatusAlive : StatusDead;

        return info;
    }
}
