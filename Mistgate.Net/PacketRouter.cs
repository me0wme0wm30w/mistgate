using Google.Protobuf;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Net;

/// <summary>
/// Dispatches decoded packets of one listener to their [Packet] handler classes. Each packet gets its own DI scope,
/// so handlers can take scoped dependencies (GameDbContext, services) in their constructor.
/// Requests without a handler fall back to a protocol-correct default reply (see PacketRegistry.AutoRepliesFor)
/// and are logged, so they stand out as work to do. On a listener that <paramref name="requiresAuth"/> (the Gateway), a
/// connection without an authenticated account gets only the [BeforeAuth] handlers; anything else is dropped.
/// </summary>
public sealed class PacketRouter(
    string name,
    IReadOnlyDictionary<ushort, Type> handlers,
    IServiceScopeFactory scopes,
    ILogger log,
    bool requiresAuth = false)
{
    /// <summary>High-frequency packets logged at Debug so the log stays readable.</summary>
    private static readonly HashSet<ushort> Noisy =
    [
        (ushort)PacketType.ClientGameSyncUser,
        (ushort)PacketType.ClientGameSyncState,
        (ushort)PacketType.ClientGameHeartbeat,
        (ushort)PacketType.ClientFrontHeartbeat,
        (ushort)PacketType.ClientGatewayHeartbeat,
    ];

    public int Count => handlers.Count;

    public async Task DispatchAsync(Session session, PacketFrame frame)
    {
        var level = Noisy.Contains(frame.Command) ? LogLevel.Debug : LogLevel.Information;
        log.Log(level, "[{L}#{Id}] C->S {Desc} hdr(flag={Flag},req={Req})",
            name, session.Id, PacketRegistry.Describe(frame.Command, frame.Body.Span), frame.Flag, frame.RequestId);

        var handlerType = handlers.GetValueOrDefault(frame.Command);
        if (requiresAuth && session.AccountId is null && !RunsBeforeAuth(handlerType))
        {
            log.LogWarning("[{L}#{Id}] {Name} before authentication: dropped",
                name, session.Id, PacketRegistry.Name(frame.Command));
            return;
        }

        if (handlerType is null)
        {
            await FallbackAsync(session, frame);
            return;
        }

        // A failing handler must not take the whole session down with it.
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var handler = (IPacketHandler)ActivatorUtilities.CreateInstance(scope.ServiceProvider, handlerType);
            var request = PacketRegistry.Parse(frame.Command, frame.Body.Span)
                          ?? (IMessage)Activator.CreateInstance(handler.RequestType)!;

            await handler.HandleAsync(new PacketContext(session, frame, scope.ServiceProvider, log), request);
        }
        catch (Exception error)
        {
            log.LogError(error, "[{L}#{Id}] {Handler} failed on {Name}",
                name, session.Id, handlerType.Name, PacketRegistry.Name(frame.Command));
        }
    }

    private static bool RunsBeforeAuth(Type? handlerType) =>
        handlerType?.IsDefined(typeof(BeforeAuthAttribute), inherit: false) == true;

    private async Task FallbackAsync(Session session, PacketFrame frame)
    {
        var replies = PacketRegistry.AutoRepliesFor(frame.Command);
        if (replies.Length == 0)
        {
            log.LogWarning("[{L}#{Id}] no handler for {Name}({Cmd})",
                name, session.Id, PacketRegistry.Name(frame.Command), frame.Command);
            return;
        }

        var replyNames = string.Join(" + ", replies.Select(PacketRegistry.Name));
        log.LogWarning("[{L}#{Id}] no handler for {Req}; default reply {Replies}",
            name, session.Id, PacketRegistry.Name(frame.Command), replyNames);

        foreach (var reply in replies)
        {
            await session.SendAsync(reply, PacketRegistry.DefaultBody(reply));
        }
    }
}
