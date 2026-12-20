using Microsoft.Extensions.Logging;
using Mistgate.Game.Cluster;
using Mistgate.Game.World;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.GuildWars.Siege;

/// <summary>
/// Siege eve event windows of every castle (<see cref="SiegeEveCalendar"/>) and their clock: whenever a window opens or
/// closes, everyone online gets the new event list (WORLD_CLIENT_NTF_SIEGE_EVENT_INFO). The clock starts with the war
/// clock and, in a cluster, runs on the cross-server node only (the push reaches every node).
/// Restart: transient; the event windows are re-evaluated against the clock.
/// </summary>
public sealed class SiegeEveRegistry(
    GameTables data,
    GuildWarRegistry wars,
    WorldService world,
    ClusterTopologyRegistry topology,
    TimeProvider time,
    ILogger<SiegeEveRegistry> log)
{
    private static readonly TimeSpan TickInterval = TimeSpan.FromSeconds(5);

    private readonly SemaphoreSlim _tickLock = new(1, 1);
    private HashSet<(int SiegeTid, int Type, ulong Start)>? _open;
    private int _started;

    /// <summary>The event windows of every castle's siege cycle running at <paramref name="now"/>.</summary>
    public List<_siege_event_info> Events(long now)
    {
        return data.Table("GUILD_WAR_SIEGE").Rows
            .SelectMany(siege => SiegeEveCalendar.Events(wars.Schedule, siege, now))
            .ToList();
    }

    /// <summary>Start the clock (idempotent).</summary>
    public void Start()
    {
        if (!topology.HostsCrossServer || Interlocked.Exchange(ref _started, 1) == 1)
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
                await TickAsync(UnixTime.Now);
            }
            catch (Exception exception)
            {
                log.LogWarning(exception, "siege eve: tick failed");
            }
        }
        while (await timer.WaitForNextTickAsync());
    }

    /// <summary>
    /// One clock step: push the event list when the set of open windows changed since the previous step (the first step only
    /// takes note: players read the list when they log in). True = pushed.
    /// </summary>
    public async Task<bool> TickAsync(long now)
    {
        await _tickLock.WaitAsync();

        try
        {
            var events = Events(now);
            var open = events
                .Where(entry => entry.StartTime <= (ulong)now && (ulong)now < entry.EndTime)
                .Select(entry => (entry.SiegeTid, entry.SiegeEventType, entry.StartTime))
                .ToHashSet();

            var previous = _open;
            _open = open;

            if (previous is null || previous.SetEquals(open))
            {
                return false;
            }

            var notice = new WORLD_CLIENT_NTF_SIEGE_EVENT_INFO();
            notice.SiegeEventInfoList.AddRange(events);
            await world.SendAllAsync(PacketType.WorldClientNtfSiegeEventInfo, notice);

            log.LogInformation("siege eve: {Count} event window(s) open", open.Count);

            return true;
        }
        finally
        {
            _tickLock.Release();
        }
    }
}
