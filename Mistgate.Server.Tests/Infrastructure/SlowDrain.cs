using Microsoft.Extensions.Hosting;

namespace Mistgate.Server.Tests.Infrastructure;

/// <summary>
/// Stands in for the game drain: when the host begins to stop it waits <paramref name="duration"/> (the grace period)
/// before the host's services stop, while the HTTP server still accepts connections. It also notes whether the stop
/// ran into the host's shutdown timeout (something held the host up until it gave up waiting).
/// </summary>
public sealed class SlowDrain(TimeSpan duration) : IHostedLifecycleService
{
    private CancellationToken _stop;

    /// <summary>Whether the host's shutdown timeout ran out during its stop (ask once the stop has returned).</summary>
    public bool StopTimedOut => _stop.IsCancellationRequested;

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StartingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StartedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <summary>The first stop step: the drain. The host cancels the token it gets once the shutdown timeout runs out.</summary>
    public Task StoppingAsync(CancellationToken cancellationToken)
    {
        _stop = cancellationToken;

        return Task.Delay(duration, cancellationToken);
    }

    public Task StoppedAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
