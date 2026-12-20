using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Mistgate.Game.WorldServers;

/// <summary>1 s tick: visits whose window ended are sent home (WORLD_CLIENT_SERVER_EXPEDITION_RETURN_WORLD).</summary>
internal sealed class WorldVisitReturnClock(
    ConcurrentDictionary<long, WorldVisit> visits,
    IServiceScopeFactory scopes,
    TimeProvider time,
    ILogger log)
{
    private ITimer? _timer;
    private int _ticking;
    private int _inTick;

    public void Start()
    {
        if (Interlocked.Exchange(ref _ticking, 1) == 1)
        {
            return;
        }

        _timer = time.CreateTimer(_ => _ = TickAsync(), null, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));
    }

    private async Task TickAsync()
    {
        if (Interlocked.Exchange(ref _inTick, 1) == 1)
        {
            return;
        }

        try
        {
            var now = UnixTime.Now;
            var due = visits.Values.Where(v => v.EndsAt > 0 && v.EndsAt <= now && v.SessionId != 0).ToList();
            if (due.Count == 0)
            {
                return;
            }

            using var scope = scopes.CreateScope();
            var travel = scope.ServiceProvider.GetRequiredService<ServerTravelService>();

            foreach (var visit in due)
            {
                try
                {
                    await travel.ForceReturnAsync(visit, ServerTravelService.ReturnReasonTimeOver);
                }
                catch (Exception exception)
                {
                    log.LogWarning(exception, "worlds: forced return of {Character} failed", visit.CharacterId);
                }
            }
        }
        finally
        {
            Interlocked.Exchange(ref _inTick, 0);
        }
    }
}
