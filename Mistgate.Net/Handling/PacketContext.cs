using Google.Protobuf;
using Microsoft.Extensions.Logging;
using Mistgate.Protocol;

namespace Mistgate.Net.Handling;

/// <summary>Everything a handler needs about the packet it is handling.</summary>
public sealed class PacketContext(Session session, PacketFrame frame, IServiceProvider services, ILogger log)
{
    public Session Session { get; } = session;

    public PacketFrame Frame { get; } = frame;

    /// <summary>Scoped services for this packet (one GameDbContext per packet).</summary>
    public IServiceProvider Services { get; } = services;

    public ILogger Log { get; } = log;

    public PacketType Request => (PacketType)Frame.Command;

    /// <summary>Send a message on an explicit packet id (use when one message type carries several ids).</summary>
    public Task SendAsync(PacketType id, IMessage message) => Session.SendAsync((ushort)id, message.ToByteArray());

    /// <summary>Send a message whose packet id is unambiguous.</summary>
    public Task SendAsync(IMessage message) => Session.SendAsync(message);

    /// <summary>Send an empty (all-defaults) message on a packet id: result 0, empty lists.</summary>
    public Task SendEmptyAsync(PacketType id) => Session.SendAsync((ushort)id, []);

    /// <summary>Re-dispatch a request on this session as if the client had sent it (used by batch flows).</summary>
    public Task DispatchAsync(PacketType request)
    {
        if (Session.Router is not { } router)
        {
            return Task.CompletedTask;
        }

        var frame = new PacketFrame((ushort)request, 0, 0, 0, 0, ReadOnlyMemory<byte>.Empty);

        return router.DispatchAsync(Session, frame);
    }
}
