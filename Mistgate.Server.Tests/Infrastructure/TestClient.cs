using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Google.Protobuf;
using Mistgate.Game.Time;
using Mistgate.Game.World;
using Mistgate.Net;
using Mistgate.Net.Crypto;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Tests.Infrastructure;

/// <summary>
/// A logged-in client connection on a <see cref="TestServer"/>. Its <see cref="Session"/> writes to memory, so every
/// packet the server sends to it is captured as the client would receive it (<see cref="Sent"/>). Requests run like
/// PacketRouter runs them: one DI scope (one DbContext) per packet, handler created from that scope.
/// </summary>
public sealed class TestClient
{
    private readonly TestServer _server;
    private readonly MemoryStream _wire = new();

    /// <summary>Test clients hand requests to handlers directly and never send encrypted frames, so any key will
    /// do.</summary>
    private static readonly PacketCipherKey PlainOnlyKey = new(new byte[16]);

    public TestClient(TestServer server, long characterId)
    {
        _server = server;
        CharacterId = characterId;
        Session = new Session(_wire, "Test", "test", PlainOnlyKey, Logger) { CharacterId = characterId };
    }

    public long CharacterId { get; }

    public Session Session { get; }

    private ILogger Logger => _server.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Test");

    /// <summary>The client sends <paramref name="request"/>, handled by <typeparamref name="THandler"/>.</summary>
    public async Task SendAsync<THandler>(IMessage request) where THandler : IPacketHandler
    {
        await using var scope = _server.Services.CreateAsyncScope();
        var handler = ActivatorUtilities.CreateInstance<THandler>(scope.ServiceProvider);

        await handler.HandleAsync(Context(scope.ServiceProvider), request);
        await SettledAsync();
    }

    /// <summary>Run server code for this client inside one packet scope.</summary>
    public async Task RunAsync<TService>(Func<TService, PacketContext, Task> work) where TService : notnull
    {
        await using var scope = _server.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<TService>();

        await work(service, Context(scope.ServiceProvider));
        await SettledAsync();
    }

    /// <summary>
    /// Put the character into the open-world zone of <paramref name="stageId"/> at (x, y), as world entry does. Note: the
    /// first entry starts the server's world ticks (monsters, objects, reset clock); they run on
    /// <see cref="TestServer.Clock"/>, so they only step when the test advances it.
    /// </summary>
    public async Task EnterWorldAsync(int stageId, float x, float y, int worldId = 0, int level = 0)
    {
        var world = _server.Services.GetRequiredService<WorldService>();
        var player = new PlayerEntity
        {
            Session = Session,
            CharacterId = CharacterId,
            ZoneUid = 0,
            Name = $"T{CharacterId}",
            Position = new _vector3 { X = x, Y = y },
            WorldId = worldId,
            PlayWorldId = worldId,
            Level = level,
        };

        await world.EnterAsync(player, world.ZoneFor(worldId, stageId));
        await SettledAsync();
    }

    /// <summary>Every packet sent to this client so far, in order.</summary>
    public IReadOnlyList<SentPacket> Sent
    {
        get
        {
            var bytes = _wire.ToArray().AsSpan();
            var packets = new List<SentPacket>();

            while (PacketFrame.TryRead(bytes, out var used, out var frame))
            {
                packets.Add(new SentPacket((PacketType)frame.Command, frame.Body.ToArray()));
                bytes = bytes[used..];
            }

            return packets;
        }
    }

    /// <summary>Messages of one packet id sent to this client, in order.</summary>
    public IReadOnlyList<T> Received<T>(PacketType id) where T : IMessage, new()
    {
        return Sent
            .Where(packet => packet.Id == id)
            .Select(packet => packet.As<T>())
            .ToList();
    }

    /// <summary>Forget what was sent so far (assert on what one step sends).</summary>
    public void ClearSent() => _wire.SetLength(0);

    /// <summary>
    /// Wait for the work a request leaves running (the reset catch-up of a player entering a zone), so the test goes on
    /// from where the request left the server and not while it is still changing.
    /// </summary>
    private Task SettledAsync() => _server.Services.GetRequiredService<ResetClockRegistry>().CatchUpsDoneAsync();

    private PacketContext Context(IServiceProvider scope) => new(Session, default, scope, Logger);
}
