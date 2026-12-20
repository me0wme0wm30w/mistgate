using Microsoft.Extensions.Logging;
using Mistgate.Game.WorldServers;

namespace Mistgate.Game.Cluster;

/// <summary>
/// The node's life in the cluster, driven by the host (Server.Cluster.ClusterHeartbeat; the tests call it directly):
/// <list type="bullet">
/// <item><see cref="StartAsync"/>: listen on the bus, then claim a lease per hosted world and the cross-server lease. A
/// world (or the Domination server) already held by another live node stops this node from starting, so each is hosted
/// by exactly one node;</item>
/// <item><see cref="BeatAsync"/>: renew the leases, the presence and account entries, publish this node's load and read
/// the others';</item>
/// <item><see cref="StopAsync"/>: release everything so another node can take over at once.</item>
/// </list>
/// Nothing happens on a single node.
/// Restart: transient; a graceful stop releases the leases so another node can take over at once.
/// </summary>
public sealed class ClusterNodeRegistry(
    ClusterTopologyRegistry topology,
    ClusterLeaseRegistry leases,
    PresenceDirectoryRegistry directory,
    ClusterDeliveryRegistry delivery,
    AccountSessionRegistry sessions,
    ClusterLoadRegistry load,
    WorldRegistry worlds,
    ILogger<ClusterNodeRegistry> log)
{
    /// <summary>How often startup retries a hosting lease held by another node.</summary>
    public static readonly TimeSpan LeasePoll = TimeSpan.FromSeconds(1);

    /// <summary>The leases this node must hold to serve what it is configured to host.</summary>
    public IEnumerable<string> HostingLeases
    {
        get
        {
            var worldLeases = worlds.All
                .Where(hosted => topology.HostsWorld(hosted.Id))
                .Select(hosted => ClusterKeys.WorldLease(hosted.Id));

            return worldLeases.Concat(topology.HostsCrossServer ? [ClusterKeys.CrossServerLease] : []);
        }
    }

    /// <summary>
    /// Join the cluster. A hosting lease still held by another node is retried for up to <paramref name="wait"/> (the
    /// leases of a node that died run out after three heartbeats), then startup fails.
    /// </summary>
    public async Task StartAsync(TimeSpan wait, CancellationToken ct = default)
    {
        if (!topology.Clustered)
        {
            return;
        }

        delivery.Start();

        // One deadline for all the leases.
        var until = DateTimeOffset.UtcNow + wait;
        foreach (var lease in HostingLeases)
        {
            var acquired = await ClusterLockWait.UntilAsync(
                () => leases.TryAcquireAsync(lease),
                LeasePoll,
                until,
                ct: ct);
            if (!acquired)
            {
                var holder = await leases.HolderAsync(lease);
                throw new InvalidOperationException($"cluster: {lease} is already hosted by node {holder}; "
                    + "each world and the cross-server stages must be hosted by exactly one node");
            }
        }

        await BeatAsync();

        log.LogInformation("cluster: node {Node} joined, hosting {Leases}",
            topology.NodeId, string.Join(", ", leases.Held));
    }

    /// <summary>One heartbeat.</summary>
    public async Task BeatAsync()
    {
        if (!topology.Clustered)
        {
            return;
        }

        await leases.RenewAsync();

        foreach (var lost in HostingLeases.Where(lease => !leases.Holds(lease)))
        {
            log.LogError(
                "cluster: node {Node} does not hold its hosting lease {Lease} (store unreachable or another node took it)",
                topology.NodeId, lost);
        }

        await directory.RefreshAsync();
        await sessions.RefreshAsync();
        await load.BeatAsync(worlds.Visits);
    }

    /// <summary>Leave the cluster (clean shutdown).</summary>
    public async Task StopAsync()
    {
        if (!topology.Clustered)
        {
            return;
        }

        delivery.Stop();
        await load.LeaveAsync();
        await leases.ReleaseAllAsync();
    }
}
