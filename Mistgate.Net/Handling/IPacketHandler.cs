using Google.Protobuf;

namespace Mistgate.Net.Handling;

/// <summary>Non-generic view used by the dispatcher.</summary>
public interface IPacketHandler
{
    Type RequestType { get; }

    Task HandleAsync(PacketContext ctx, IMessage request);
}
