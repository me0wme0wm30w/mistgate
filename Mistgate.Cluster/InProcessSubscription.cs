namespace Mistgate.Cluster;

/// <summary>A handler registered on an <see cref="InProcessCluster"/> channel; disposing it unsubscribes.</summary>
public sealed class InProcessSubscription(
    string channel,
    Func<byte[], Task> handler,
    Action<InProcessSubscription> remove) : IDisposable
{
    public string Channel { get; } = channel;

    public Func<byte[], Task> Handler { get; } = handler;

    public void Dispose() => remove(this);
}
