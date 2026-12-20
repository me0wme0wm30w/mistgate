using Microsoft.Extensions.Logging;

namespace Mistgate.Game.GuildWars;

/// <summary>
/// The guild war clock: once <see cref="GuildWarRegistry.Start"/> opened the calendar, steps it every second (phase
/// transitions, then the running battles). The first step after the start is the boot step.
/// </summary>
public sealed class GuildWarClockRegistry(GuildWarRegistry wars, TimeProvider time, ILogger<GuildWarClockRegistry> log)
{
    private static readonly TimeSpan TickInterval = TimeSpan.FromSeconds(1);

    /// <summary>Start the clock (idempotent; nothing on a node that does not run the war calendar).</summary>
    public void Start()
    {
        if (wars.Start())
        {
            _ = Task.Run(RunAsync);
        }
    }

    private async Task RunAsync()
    {
        using var timer = new PeriodicTimer(TickInterval, time);
        var first = true;

        while (await timer.WaitForNextTickAsync())
        {
            try
            {
                await wars.TickAsync(first);
            }
            catch (Exception exception)
            {
                log.LogWarning(exception, "guild war: tick failed");
            }

            first = false;
        }
    }
}
