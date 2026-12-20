using Mistgate.Game.Cluster;

namespace Mistgate.Server.Cluster;

/// <summary>
/// Runs a cluster node's life (Game.Cluster.ClusterNodeRegistry): joins on host start (a world already hosted by a live
/// node fails the start), beats every ClusterSettings.HeartbeatSeconds, and leaves on shutdown. Registered for cluster
/// mode only.
/// </summary>
public sealed class ClusterHeartbeat(
    ClusterNodeRegistry node,
    ClusterTopologyRegistry topology,
    TimeProvider time,
    ILogger<ClusterHeartbeat> log) : BackgroundService
{
    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        await node.StartAsync(topology.EntryTtl, cancellationToken);
        await base.StartAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(topology.Heartbeat, time);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await BeatAsync();
            }
        }
        catch (OperationCanceledException)
        {
            // The host is stopping.
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);

        try
        {
            await node.StopAsync();
        }
        catch (Exception exception)
        {
            log.LogWarning(exception, "cluster: node {Node} did not leave cleanly", topology.NodeId);
        }
    }

    private async Task BeatAsync()
    {
        try
        {
            await node.BeatAsync();
        }
        catch (Exception exception)
        {
            log.LogWarning(exception, "cluster: heartbeat of node {Node} failed", topology.NodeId);
        }
    }
}
