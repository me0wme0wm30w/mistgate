using Google.Protobuf;

namespace Mistgate.Net.Handling;

/// <summary>
/// One handler per client request. Subclass, annotate with [Packet(PacketType.CLIENT_...)], take dependencies in the
/// constructor (handlers are created per packet from a DI scope) and implement <see cref="HandleAsync"/>.
/// </summary>
public abstract class PacketHandler<TRequest> : IPacketHandler where TRequest : IMessage
{
    public Type RequestType => typeof(TRequest);

    public abstract Task HandleAsync(PacketContext ctx, TRequest request);

    Task IPacketHandler.HandleAsync(PacketContext ctx, IMessage request) => HandleAsync(ctx, (TRequest)request);
}
