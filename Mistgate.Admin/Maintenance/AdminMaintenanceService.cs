using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Mistgate.Admin.Audit;
using Mistgate.Game.Runtime;
using Mistgate.Game.World;

namespace Mistgate.Admin.Maintenance;

/// <summary>
/// Maintenance: the graceful stop of this node. Stopping asks the host to shut down, which runs the drain first (no new
/// logins or entries, the maintenance notice, the grace period, the final snapshot and saves; see DEPLOY.md). A stop
/// cannot be called back once requested.
/// </summary>
public sealed class AdminMaintenanceService(
    IHostApplicationLifetime lifetime,
    ServerDrainRegistry drain,
    WorldService world,
    AdminAuditService audit,
    ILogger<AdminMaintenanceService> log)
{
    public AdminMaintenanceView State() => new(
        lifetime.ApplicationStopping.IsCancellationRequested,
        drain.Draining,
        world.Online.Count(),
        (int)drain.Grace.TotalSeconds);

    /// <summary>Begin the graceful stop (idempotent). <paramref name="actor"/> is the admin, or the local stop token.</summary>
    public async Task<AdminMaintenanceView> StopAsync(string actor)
    {
        if (!lifetime.ApplicationStopping.IsCancellationRequested)
        {
            await audit.WriteAsync(actor, AdminActions.Stop, "server", details: $"{world.Online.Count()} players online");
            log.LogWarning("maintenance: graceful stop requested by {Actor}", actor);
            lifetime.StopApplication();
        }

        return State() with { Stopping = true };
    }
}
