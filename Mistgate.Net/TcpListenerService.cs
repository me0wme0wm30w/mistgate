using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Mistgate.Net.Crypto;

namespace Mistgate.Net;

/// <summary>Accept loop for one listener (Front, Gateway, ...).</summary>
public sealed class TcpListenerService(
    string name,
    int port,
    PacketRouter router,
    PacketCipherKey key,
    ILogger log) : BackgroundService
{
    private const int AcceptBacklog = 128;

    public ConcurrentDictionary<long, Session> Sessions { get; } = new();

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        listener.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
        listener.Bind(new IPEndPoint(IPAddress.Any, port));
        listener.Listen(AcceptBacklog);

        log.LogInformation("[{Name}] listening on :{Port} ({Count} handlers)", name, port, router.Count);

        while (!ct.IsCancellationRequested)
        {
            Socket socket;
            try
            {
                socket = await listener.AcceptAsync(ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            var session = new Session(socket, name, key, log) { Router = router };
            Sessions[session.Id] = session;
            log.LogInformation("[{Name}#{Id}] connected from {Remote}", name, session.Id, session.Remote);

            _ = Task.Run(() => ServeAsync(session, ct), ct);
        }

        listener.Dispose();
    }

    private async Task ServeAsync(Session session, CancellationToken ct)
    {
        await session.RunAsync(router.DispatchAsync, ct);
        Sessions.TryRemove(session.Id, out _);

        try
        {
            session.RaiseClosed();
        }
        catch (Exception error)
        {
            log.LogError(error, "[{Name}#{Id}] close handlers failed", name, session.Id);
        }

        log.LogInformation("[{Name}#{Id}] disconnected", name, session.Id);
        await session.DisposeAsync();
    }
}
