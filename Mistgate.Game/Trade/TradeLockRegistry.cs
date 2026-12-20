using Mistgate.Cluster;
using Mistgate.Game.Cluster;

namespace Mistgate.Game.Trade;

/// <summary>
/// Serialises exchange mutations (register / purchase / cancel / calculate) so a listing is never sold twice. The
/// exchange is shared by every node of a cluster, so there the local gate also takes a cluster-wide lock (set-if-absent
/// in the shared store, released right after, expiring by itself if its node dies). A single node only uses the local
/// gate, as before.
/// Restart: transient; a lock lasts one exchange operation, whose outcome is in the database.
/// </summary>
public sealed class TradeLockRegistry(ClusterTopologyRegistry topology, IClusterStore store)
{
    public const string LockName = "exchange";

    /// <summary>The cluster lock frees itself after this long if its holder died mid-mutation.</summary>
    public static readonly TimeSpan Hold = TimeSpan.FromSeconds(10);

    /// <summary>How long a mutation waits for another node's before giving up.</summary>
    public static readonly TimeSpan MaxWait = TimeSpan.FromSeconds(5);

    /// <summary>How often a waiting mutation retries the cluster lock.</summary>
    public static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(20);

    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <summary>Run <paramref name="action"/> while holding the exchange lock.</summary>
    public async Task<T> RunAsync<T>(Func<Task<T>> action, CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct);
        try
        {
            if (!topology.Clustered)
            {
                return await action();
            }

            var token = await AcquireClusterLockAsync(ct);
            try
            {
                return await action();
            }
            finally
            {
                await store.ReleaseIfMatchAsync(ClusterKeys.Lock(LockName), token);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<string> AcquireClusterLockAsync(CancellationToken ct)
    {
        var token = $"{topology.NodeId}:{Guid.NewGuid():N}";
        var until = DateTimeOffset.UtcNow + MaxWait;

        var key = ClusterKeys.Lock(LockName);
        var acquired = await ClusterLockWait.AcquireAsync(store, key, token, Hold, Poll, until, ct: ct);
        if (!acquired)
        {
            throw new TimeoutException("exchange: the cluster lock is held by another node");
        }

        return token;
    }
}
