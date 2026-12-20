using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Mistgate.Game.Cluster;

namespace Mistgate.Admin.Announcements;

/// <summary>
/// Sends the scheduled notices when they are due (checked every few seconds). In a cluster only the node hosting the
/// cross-server content runs it, so each notice is shown once; it reaches the other nodes' players over the bus.
/// </summary>
public sealed class AdminNoticeScheduler(
    IServiceScopeFactory scopes,
    ClusterTopologyRegistry topology,
    TimeProvider time,
    ILogger<AdminNoticeScheduler> log) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!topology.HostsCrossServer)
        {
            return;
        }

        using var timer = new PeriodicTimer(Interval, time);

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await SendDueAsync();
            }
        }
        catch (OperationCanceledException)
        {
            // The host is stopping.
        }
    }

    private async Task SendDueAsync()
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<AdminAnnouncementService>().SendDueAsync(DateTime.UtcNow);
        }
        catch (Exception exception)
        {
            log.LogWarning(exception, "notices: sending scheduled notices failed");
        }
    }
}
