using Mistgate.Cluster;
using Mistgate.Game.Cluster;

namespace Mistgate.Server.Cluster;

/// <summary>
/// Schema migrations on startup, one node at a time: nodes of a cluster starting together would otherwise apply the
/// same
/// PostgreSQL migrations concurrently. The first node takes a lock in the cluster store and migrates; the others wait
/// for
/// it, then find nothing left to apply. A single node migrates directly, as before.
/// </summary>
public static class ClusterMigrationLock
{
    public const string LockName = "migrations";

    /// <summary>The lock frees itself after this long if its node died while migrating.</summary>
    public static readonly TimeSpan Hold = TimeSpan.FromMinutes(10);

    /// <summary>How often a waiting node retries the lock (it waits without a deadline).</summary>
    public static readonly TimeSpan Poll = TimeSpan.FromSeconds(1);

    public static async Task RunAsync(IServiceProvider services, Func<Task> migrate, CancellationToken ct = default)
    {
        var topology = services.GetRequiredService<ClusterTopologyRegistry>();
        if (!topology.Clustered)
        {
            await migrate();
            return;
        }

        var store = services.GetRequiredService<IClusterStore>();
        var key = ClusterKeys.Lock(LockName);
        await ClusterLockWait.AcquireAsync(store, key, topology.NodeId, Hold, Poll, until: null, ct: ct);

        try
        {
            await migrate();
        }
        finally
        {
            await store.ReleaseIfMatchAsync(key, topology.NodeId);
        }
    }
}
