using Mistgate.Config;
using Mistgate.Game.Runtime;

namespace Mistgate.Server.Lifecycle;

/// <summary>
/// Keeps the live game state safe across restarts (Game.Runtime.RuntimeStateRegistry): a checkpoint every
/// RuntimeStateSettings.CheckpointSeconds while the server runs, and on a graceful stop (SIGTERM, Ctrl+C, the host
/// stopping) the drain before anything else stops: new logins and entries are refused, players are told and given the
/// grace period to leave, the state is saved, then everyone still online is saved and disconnected. The game ports and
/// (in a cluster) the world leases are released afterwards by their own services.
/// </summary>
public sealed class RuntimeStateHost(
    RuntimeStateRegistry runtime,
    ServerDrainRegistry drain,
    ServerConfig config,
    TimeProvider time,
    ILogger<RuntimeStateHost> log) : BackgroundService, IHostedLifecycleService
{
    public Task StartingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StartedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppingAsync(CancellationToken cancellationToken) => DrainAsync(cancellationToken);

    public Task StoppedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var seconds = config.RuntimeState.CheckpointSeconds;
        if (seconds <= 0)
        {
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(seconds), time);

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await CheckpointAsync();
            }
        }
        catch (OperationCanceledException)
        {
            // The host is stopping; the drain wrote the last snapshot.
        }
    }

    private async Task CheckpointAsync()
    {
        // Once draining, the drain owns the final snapshot.
        if (drain.Draining)
        {
            return;
        }

        try
        {
            await runtime.SaveAllAsync(DateTime.UtcNow);
        }
        catch (Exception exception)
        {
            log.LogWarning(exception, "runtime state: checkpoint failed");
        }
    }

    private async Task DrainAsync(CancellationToken cancellation)
    {
        if (!await drain.BeginAsync())
        {
            return;
        }

        var everyoneLeft = await drain.WaitForPlayersAsync(drain.Grace, cancellation);
        log.LogInformation("drain: {Outcome}", everyoneLeft ? "every player left" : "grace period over");

        try
        {
            var saved = await runtime.SaveAllAsync(DateTime.UtcNow);
            log.LogInformation("drain: {Count} runtime states saved", saved);
        }
        catch (Exception exception)
        {
            log.LogError(exception, "drain: saving the runtime state failed");
        }

        var disconnected = await drain.DisconnectAllAsync();
        log.LogInformation("drain: {Count} players saved and disconnected", disconnected);
    }
}
