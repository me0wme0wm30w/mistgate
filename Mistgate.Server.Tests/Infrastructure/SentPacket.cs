using Google.Protobuf;
using Mistgate.Protocol;

namespace Mistgate.Server.Tests.Infrastructure;

/// <summary>One server-to-client frame as the client would receive it.</summary>
public sealed record SentPacket(PacketType Id, byte[] Body)
{
    public T As<T>() where T : IMessage, new()
    {
        var message = new T();
        message.MergeFrom(Body);

        return message;
    }
}
