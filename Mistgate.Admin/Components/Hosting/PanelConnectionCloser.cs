using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Mistgate.Admin.Components.Hosting;

/// <summary>
/// Closes the panel's open connections when the host stops. Hosted services stop after the game drain (which runs while
/// the host begins to stop) and before the web server, so an open panel tab no longer holds the web server until its
/// shutdown timeout.
/// </summary>
public sealed class PanelConnectionCloser(PanelConnections connections, ILogger<PanelConnectionCloser> log) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StopAsync(CancellationToken cancellationToken)
    {
        if (connections.AbortAll() is > 0 and var closed)
        {
            log.LogInformation("admin panel: {Count} open panel connections closed for the stop", closed);
        }

        return Task.CompletedTask;
    }
}
