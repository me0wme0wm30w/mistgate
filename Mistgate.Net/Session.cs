using System.Net.Sockets;
using Google.Protobuf;
using Microsoft.Extensions.Logging;
using Mistgate.Net.Crypto;

namespace Mistgate.Net;

/// <summary>One TCP connection from a client to a Front or Gateway listener.</summary>
public sealed class Session : IAsyncDisposable
{
    private const int InitialReadBufferSize = 64 * 1024;
    private const int RawDumpHexLimit = 256;

    private static long _nextId;

    private readonly Stream _stream;
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private readonly ILogger _log;
    private readonly CancellationTokenSource _cts = new();

    /// <summary>Client->server frames: plain or AES (stock client), detected from the first frame.</summary>
    private readonly PacketCipher _cipher;
    private readonly InboundFrameReader _reader;
    private bool _loggedMode;
    private long? _accountId;

    /// <summary>Above 0: log the first N raw reads of a connection (encryption diagnostics).</summary>
    private int _rawDump = 0;

    public Session(Socket socket, string listener, PacketCipherKey key, ILogger log)
        : this(Connect(socket), listener, socket.RemoteEndPoint?.ToString() ?? "?", key, log) { }

    /// <summary>
    /// A session over any duplex byte stream (TCP uses the socket's NetworkStream; tests use an in-memory stream).
    /// </summary>
    public Session(Stream stream, string listener, string remote, PacketCipherKey key, ILogger log)
    {
        _stream = stream;
        _cipher = new PacketCipher(key);
        _reader = new InboundFrameReader(_cipher);
        _log = log;
        Listener = listener;
        Remote = remote;
    }

    /// <summary>Raised once when the connection ends (world cleanup, final saves).</summary>
    public event Action<Session>? Closed;

    public long Id { get; } = Interlocked.Increment(ref _nextId);

    public string Remote { get; }

    public string Listener { get; }

    /// <summary>
    /// Authenticated account on this connection (set by Front service auth / Gateway auth); setting it records
    /// <see cref="AuthenticatedAt"/>.
    /// </summary>
    public long? AccountId
    {
        get => _accountId;
        set
        {
            _accountId = value;
            AuthenticatedAt = DateTime.UtcNow;
        }
    }

    /// <summary>When <see cref="AccountId"/> was last set (UTC).</summary>
    public DateTime AuthenticatedAt { get; private set; }

    /// <summary>
    /// World this connection plays on (Front world select ticket / reconnect transit); null = the default world.
    /// </summary>
    public int? WorldId { get; set; }

    /// <summary>Character selected on this connection (set by lobby select / game login).</summary>
    public long? CharacterId { get; set; }

    /// <summary>Last time the character position was persisted (movement saves are throttled).</summary>
    public DateTime LastLocationSave { get; set; }

    /// <summary>Router serving this connection (lets handlers re-dispatch synthetic requests).</summary>
    public PacketRouter? Router { get; set; }

    /// <summary><see cref="Close"/> was called (the read loop ends and the connection is dropped).</summary>
    public bool CloseRequested => _cts.IsCancellationRequested;

    public async Task RunAsync(Func<Session, PacketFrame, Task> onPacket, CancellationToken ct)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, _cts.Token);
        var buffer = new byte[InitialReadBufferSize];
        int buffered = 0;

        try
        {
            while (!linked.IsCancellationRequested)
            {
                int read = await _stream.ReadAsync(buffer.AsMemory(buffered), linked.Token);
                if (read == 0)
                {
                    break;
                }

                LogRawRead(buffer, buffered, read);
                buffered += read;

                int offset = await DispatchFramesAsync(buffer, buffered, onPacket);

                if (offset > 0)
                {
                    Buffer.BlockCopy(buffer, offset, buffer, 0, buffered - offset);
                    buffered -= offset;
                }

                if (buffered == buffer.Length)
                {
                    Array.Resize(ref buffer, buffer.Length * 2);
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (IOException)
        {
        }
        catch (Exception error)
        {
            _log.LogError(error, "[{L}#{Id}] session error", Listener, Id);
        }
    }

    public Task SendAsync(IMessage message) => SendAsync(PacketRegistry.IdOf(message), message.ToByteArray());

    public async Task SendAsync(ushort command, byte[] body)
    {
        if (!PacketRegistry.IsClientReceived(command))
        {
            _log.LogWarning("[{L}#{Id}] sending {Name}({Cmd}) which the client does not handle",
                Listener, Id, PacketRegistry.Name(command), command);
        }

        var frame = PacketFrame.Write(command, body);
        _log.LogInformation("[{L}#{Id}] S->C {Desc}", Listener, Id, PacketRegistry.Describe(command, body));

        await _sendLock.WaitAsync();
        try
        {
            await _stream.WriteAsync(frame);
        }
        finally
        {
            _sendLock.Release();
        }
    }

    public void Close() => _cts.Cancel();

    public async ValueTask DisposeAsync()
    {
        _cts.Cancel();
        await _stream.DisposeAsync();
        _sendLock.Dispose();
        _cipher.Dispose();
    }

    internal void RaiseClosed() => Closed?.Invoke(this);

    private static NetworkStream Connect(Socket socket)
    {
        socket.NoDelay = true;

        return new NetworkStream(socket, ownsSocket: true);
    }

    /// <summary>Hands every complete frame in the buffer to <paramref name="onPacket"/>; returns the bytes consumed.</summary>
    private async Task<int> DispatchFramesAsync(byte[] buffer, int buffered, Func<Session, PacketFrame, Task> onPacket)
    {
        int offset = 0;

        while (_reader.TryRead(buffer.AsSpan(offset, buffered - offset), out var used, out var frame))
        {
            LogModeOnce();
            offset += used;
            await onPacket(this, frame);
        }

        return offset;
    }

    private void LogModeOnce()
    {
        if (_loggedMode || _reader.Encrypted is not { } encrypted)
        {
            return;
        }

        _loggedMode = true;
        _log.LogInformation("[{L}#{Id}] client frames: {Mode}",
            Listener, Id, encrypted ? "encrypted (stock client)" : "plain");
    }

    private void LogRawRead(byte[] buffer, int start, int count)
    {
        if (_rawDump-- <= 0)
        {
            return;
        }

        _log.LogInformation("[{L}#{Id}] RAW {N} bytes: {Hex}",
            Listener, Id, count, Convert.ToHexString(buffer, start, Math.Min(count, RawDumpHexLimit)));
    }
}
