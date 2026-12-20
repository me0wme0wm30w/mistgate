using Microsoft.Extensions.Logging;

namespace Mistgate.Game.Buffs;

/// <summary>
/// The buff loop's clock: steps <see cref="BuffTickRegistry"/> every <see cref="BuffRegistry.TickMs"/> ms, from the first
/// buff on.
/// </summary>
public sealed class BuffClockRegistry(BuffTickRegistry ticks, TimeProvider time, ILogger<BuffClockRegistry> log)
{
    private int _started;

    /// <summary>Start the loop (idempotent).</summary>
    public void StartLoop()
    {
        if (Interlocked.Exchange(ref _started, 1) == 0)
        {
            _ = Task.Run(LoopAsync);
        }
    }

    private async Task LoopAsync()
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(BuffRegistry.TickMs), time);

        while (await timer.WaitForNextTickAsync())
        {
            try
            {
                await ticks.TickAsync();
            }
            catch (Exception exception)
            {
                log.LogWarning(exception, "buffs: tick failed");
            }
        }
    }
}
