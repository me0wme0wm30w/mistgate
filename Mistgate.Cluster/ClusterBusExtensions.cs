using System.Text.Json;

namespace Mistgate.Cluster;

/// <summary>Typed messages on top of <see cref="IClusterBus"/> (JSON via <see cref="ClusterCodec"/>).</summary>
public static class ClusterBusExtensions
{
    public static Task PublishAsync<T>(this IClusterBus bus, string channel, T message)
    {
        return bus.PublishAsync(channel, ClusterCodec.ToBytes(message));
    }

    /// <summary>
    /// Subscribe to messages of type <typeparamref name="T"/>; payloads that do not decode are dropped.
    /// </summary>
    public static IDisposable Subscribe<T>(this IClusterBus bus, string channel, Func<T, Task> handler)
        where T : class
    {
        return bus.Subscribe(channel, payload => TryDecode<T>(payload) is { } message
            ? handler(message)
            : Task.CompletedTask);
    }

    private static T? TryDecode<T>(byte[] payload)
        where T : class
    {
        try
        {
            return ClusterCodec.FromBytes<T>(payload);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
