using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Mistgate.Cluster;

namespace Mistgate.Game.Cluster;

/// <summary>
/// Named leases: at most one node of the cluster holds a lease at a time (set-if-absent with a TTL, renewed by every
/// heartbeat while held, lost when the holder stops renewing). Used for what exactly one node may do: host a world, host
/// the cross-server stages, run a global job (<see cref="RunExclusiveAsync"/>). A single node holds every lease without
/// touching the store.
/// Restart: transient; leases are released on a graceful stop and claimed again at boot.
/// </summary>
public sealed class ClusterLeaseRegistry(
    ClusterTopologyRegistry topology,
    IClusterStore store,
    ILogger<ClusterLeaseRegistry> log)
{
    private readonly ConcurrentDictionary<string, bool> _held = new();

    /// <summary>Lease names this node holds right now.</summary>
    public IEnumerable<string> Held => _held.Keys;

    /// <summary>This node holds <paramref name="name"/> (as of the last acquire / renew).</summary>
    public bool Holds(string name) => !topology.Clustered || _held.ContainsKey(name);

    /// <summary>Take the lease if free, or keep it if already ours. True = this node holds it now.</summary>
    public async Task<bool> TryAcquireAsync(string name)
    {
        if (!topology.Clustered)
        {
            return true;
        }

        var key = ClusterKeys.Lease(name);
        var ours = await store.SetIfAbsentAsync(key, topology.NodeId, topology.EntryTtl)
            || await store.ExtendIfMatchAsync(key, topology.NodeId, topology.EntryTtl);

        if (ours && _held.TryAdd(name, true))
        {
            log.LogInformation("cluster: node {Node} took lease {Lease}", topology.NodeId, name);
        }

        if (!ours && _held.TryRemove(name, out _))
        {
            log.LogWarning("cluster: node {Node} lost lease {Lease}", topology.NodeId, name);
        }

        return ours;
    }

    /// <summary>The node holding a lease (null = free).</summary>
    public Task<string?> HolderAsync(string name)
    {
        return topology.Clustered
            ? store.GetAsync(ClusterKeys.Lease(name))
            : Task.FromResult<string?>(topology.NodeId);
    }

    /// <summary>
    /// Heartbeat: renew every held lease (a lease that expired meanwhile is retaken when still free).
    /// </summary>
    public async Task RenewAsync()
    {
        foreach (var name in _held.Keys.ToList())
        {
            await TryAcquireAsync(name);
        }
    }

    public async Task ReleaseAsync(string name)
    {
        if (!topology.Clustered || !_held.TryRemove(name, out _))
        {
            return;
        }

        await store.ReleaseIfMatchAsync(ClusterKeys.Lease(name), topology.NodeId);
    }

    public async Task ReleaseAllAsync()
    {
        foreach (var name in _held.Keys.ToList())
        {
            await ReleaseAsync(name);
        }
    }

    /// <summary>
    /// Run a global job (one that touches shared rows, e.g. for offline players) on the one node holding its lease; the
    /// other nodes skip it. True = it ran here. A single node always runs it.
    /// </summary>
    public async Task<bool> RunExclusiveAsync(string job, Func<Task> work)
    {
        if (!await TryAcquireAsync(job))
        {
            return false;
        }

        await work();

        return true;
    }
}
