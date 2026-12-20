using StackExchange.Redis;

namespace Mistgate.Cluster.Redis;

/// <summary>One Redis channel subscription (<see cref="RedisCluster.Subscribe"/>); disposing it unsubscribes.</summary>
public sealed class RedisSubscription(ChannelMessageQueue queue) : IDisposable
{
    public void Dispose() => queue.Unsubscribe();
}
