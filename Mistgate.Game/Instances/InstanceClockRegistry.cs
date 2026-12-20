namespace Mistgate.Game.Instances;

/// <summary>
/// The instance clock: steps <see cref="InstanceRegistry"/> every second (timed-out, finished and abandoned instances,
/// expired shared timed-dungeon stays). Started once at server start.
/// </summary>
public sealed class InstanceClockRegistry(InstanceRegistry instances, TimeProvider time)
{
    private static readonly TimeSpan TickInterval = TimeSpan.FromSeconds(1);

    private int _started;

    /// <summary>Start the clock (idempotent).</summary>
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

        while (await timer.WaitForNextTickAsync())
        {
            await instances.TickAsync(UnixTime.Now);
        }
    }
}
