using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Mistgate.Game.PlayerKill;

/// <summary>
/// Clock of the wanted list: every minute the bounties whose time is over end and their prizes go back to their
/// registrants (<see cref="WantedBountyService.ExpireAsync"/>).
/// Restart: database; bounties that ran out while the server was down end at the first tick.
/// </summary>
public sealed class WantedExpiryRegistry(IServiceScopeFactory scopes, TimeProvider time, ILogger<WantedExpiryRegistry> log)
{
    private static readonly TimeSpan TickInterval = TimeSpan.FromMinutes(1);

    private int _started;

    /// <summary>Start the clock (idempotent; started with the server).</summary>
    public void Start()
    {
        if (Interlocked.Exchange(ref _started, 1) == 0)
        {
            _ = Task.Run(RunAsync);
        }
    }

    private async Task RunAsync()
    {
        using var timer = new PeriodicTimer(TickInterval, time);

        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var bounties = scope.ServiceProvider.GetRequiredService<WantedBountyService>();

                var expired = await bounties.ExpireAsync(DateTime.UtcNow);
                if (expired > 0)
                {
                    log.LogInformation("wanted: {Count} bounties expired and were refunded", expired);
                }
            }
            catch (Exception exception)
            {
                log.LogWarning(exception, "wanted: expiry tick failed");
            }
        }
        while (await timer.WaitForNextTickAsync());
    }
}
