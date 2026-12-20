namespace Mistgate.Cluster;

/// <summary>
/// Publish / subscribe between the nodes of a cluster. Delivery is at most once and fire-and-forget (Redis pub/sub
/// semantics): a node that is not subscribed when a message is published never sees it. A publisher also receives its
/// own messages when it is subscribed to the channel; receivers skip their own by the sender node id carried in the
/// message. Typed helpers: <see cref="ClusterBusExtensions"/>.
/// </summary>
public interface IClusterBus
{
    Task PublishAsync(string channel, byte[] payload);

    /// <summary>
    /// Call <paramref name="handler"/> for every message published on <paramref name="channel"/> until the result is
    /// disposed.
    /// </summary>
    IDisposable Subscribe(string channel, Func<byte[], Task> handler);
}
