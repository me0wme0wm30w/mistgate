using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Reflection;
using System.Text.Json;
using Google.Protobuf;
using Google.Protobuf.Reflection;
using Mistgate.Protocol;

namespace Mistgate.Net;

/// <summary>
/// Maps PacketType ids to protobuf messages.
///
/// The authoritative table is packetmap.json (packet id -> message, and whether the client handles the id when the
/// server sends it). Most packets use a message named like the PacketType value, but some don't, so the table, not the
/// name, is the source of truth.
/// </summary>
public static class PacketRegistry
{
    private const string PacketMapFile = "packetmap.json";
    private const string ClientPrefix = "CLIENT_";
    private const int DescribeHexLimit = 64;

    // load-time tables: filled once by the static constructor, read-only afterwards
    private static readonly FrozenDictionary<ushort, string> NameById;
    private static readonly FrozenDictionary<string, ushort> IdByName;
    private static readonly FrozenDictionary<ushort, MessageParser> ParserById;
    private static readonly FrozenDictionary<ushort, Type> TypeById;
    private static readonly FrozenDictionary<Type, ushort[]> IdsByType;
    private static readonly FrozenSet<ushort> ClientRecv;

    /// <summary>
    /// Heartbeats are handled by the client's connection layer although the packet map does not list them as received.
    /// </summary>
    private static readonly ushort[] HeartbeatIds = [28005, 28037, 28052];

    private static readonly string[] ServerSides =
        ["GAME", "WORLD", "LOBBY", "GATEWAY", "FRONT", "CHATTING", "TRADE", "SHOP", "COMMUNITY"];

    /// <summary>Runtime cache: filled lazily by <see cref="AutoRepliesFor"/> from any session thread.</summary>
    private static readonly ConcurrentDictionary<ushort, ushort[]> AutoRepliesCache = new();

    private static readonly JsonFormatter Json = new(JsonFormatter.Settings.Default.WithFormatDefaultValues(false));

    public static int MessageCount => ParserById.Count;

    public static int PacketCount => NameById.Count;

    static PacketRegistry()
    {
        var nameById = new Dictionary<ushort, string>();
        var idByName = new Dictionary<string, ushort>();
        var packetTypes = InfoProtocolReflection.Descriptor.EnumTypes.First(e => e.Name == "PacketType");

        foreach (var value in packetTypes.Values)
        {
            nameById.TryAdd(checked((ushort)value.Number), value.Name);
            idByName.TryAdd(value.Name, checked((ushort)value.Number));
        }

        var messagesByName = MessageDescriptorsByName();
        var clientRecv = new HashSet<ushort>(HeartbeatIds);
        var parserById = new Dictionary<ushort, MessageParser>();
        var typeById = new Dictionary<ushort, Type>();
        var idsByType = new Dictionary<Type, List<ushort>>();

        var mapPath = Path.Combine(AppContext.BaseDirectory, PacketMapFile);
        using var document = JsonDocument.Parse(File.ReadAllText(mapPath));

        foreach (var packet in document.RootElement.GetProperty("packets").EnumerateObject())
        {
            var id = ushort.Parse(packet.Name);
            var messageName = packet.Value.GetProperty("message").GetString()!;

            if (packet.Value.TryGetProperty("clientRecv", out var received) && received.GetBoolean())
            {
                clientRecv.Add(id);
            }

            if (!messagesByName.TryGetValue(messageName, out var message))
            {
                continue;
            }

            parserById[id] = message.Parser;
            typeById[id] = message.ClrType;

            if (!idsByType.TryGetValue(message.ClrType, out var ids))
            {
                idsByType[message.ClrType] = ids = [];
            }

            ids.Add(id);
        }

        NameById = nameById.ToFrozenDictionary();
        IdByName = idByName.ToFrozenDictionary();
        ParserById = parserById.ToFrozenDictionary();
        TypeById = typeById.ToFrozenDictionary();
        IdsByType = idsByType.ToFrozenDictionary(pair => pair.Key, pair => pair.Value.ToArray());
        ClientRecv = clientRecv.ToFrozenSet();
    }

    /// <summary>
    /// Reply id for a client request that has no handler yet: CLIENT_&lt;SRV&gt;_&lt;X&gt; -> &lt;SRV&gt;_CLIENT_&lt;X&gt;
    /// (or &lt;OTHER&gt;_CLIENT_&lt;X&gt;), restricted to ids the client actually receives. Lets the client move through
    /// request/response sequences (e.g. post-login data loading) with default replies while real handlers are written.
    /// </summary>
    public static ushort? AutoReplyFor(ushort request)
    {
        var first = AutoRepliesFor(request).FirstOrDefault();

        return first != 0 ? first : null;
    }

    /// <summary>
    /// Reply ids for a client request without a handler, in send order. Naming rules of the protocol:
    ///   CLIENT_&lt;SRV&gt;_X            -> &lt;SRV&gt;_CLIENT_X   (any server side)
    ///   CLIENT_&lt;SRV&gt;_REQ_X        -> &lt;SRV&gt;_CLIENT_ACK_X
    ///   CLIENT_&lt;SRV&gt;_GET_X        -> &lt;SRV&gt;_CLIENT_X
    ///   CLIENT_&lt;SRV&gt;_..REQUEST_X  -> &lt;SRV&gt;_CLIENT_..RESPONSE_X
    ///   CLIENT_&lt;SRV&gt;_X            -> &lt;SRV&gt;_CLIENT_NOTIFY_X
    ///   CLIENT_&lt;SRV&gt;_X            -> &lt;SRV&gt;_CLIENT_X_DATA
    ///   CLIENT_&lt;SRV&gt;_X (lists)    -> &lt;SRV&gt;_CLIENT_X_START + &lt;SRV&gt;_CLIENT_X_END
    /// Only ids the client actually receives are returned.
    /// </summary>
    public static ushort[] AutoRepliesFor(ushort request) => AutoRepliesCache.GetOrAdd(request, ComputeAutoReplies);

    /// <summary>Serialized default (all-fields-zero) message for an id: result 0, empty lists.</summary>
    public static byte[] DefaultBody(ushort id) => [];

    /// <summary>True if the client handles this id when the server sends it.</summary>
    public static bool IsClientReceived(ushort id) => ClientRecv.Contains(id);

    public static string Name(ushort id) => NameById.TryGetValue(id, out var name) ? name : $"UNKNOWN_{id}";

    /// <summary>Message type the client expects for this packet id.</summary>
    public static Type? TypeOf(ushort id) => TypeById.GetValueOrDefault(id);

    /// <summary>
    /// The packet id for a message when it's unambiguous (the message carries exactly one packet).
    /// Messages reused by several packets (e.g. _packet_c_auth) must be sent with an explicit id.
    /// </summary>
    public static ushort IdOf(IMessage message)
    {
        if (!IdsByType.TryGetValue(message.GetType(), out var ids))
        {
            throw new InvalidOperationException($"{message.Descriptor.Name} is not mapped to any PacketType");
        }

        if (ids.Length == 1)
        {
            return ids[0];
        }

        // Server->client: only ids the client handles are useful.
        var received = ids.Where(ClientRecv.Contains).ToArray();
        if (received.Length == 1)
        {
            return received[0];
        }

        if (received.Length > 1)
        {
            ids = received;
        }

        // Prefer the id whose enum name equals the message name.
        foreach (var id in ids)
        {
            if (Name(id) == message.Descriptor.Name)
            {
                return id;
            }
        }

        var candidates = string.Join(",", ids.Select(Name));
        throw new InvalidOperationException(
            $"{message.Descriptor.Name} carries several packets ({candidates}); pass the PacketType explicitly");
    }

    public static IMessage? Parse(ushort id, ReadOnlySpan<byte> body) =>
        ParserById.TryGetValue(id, out var parser) ? parser.ParseFrom(body.ToArray()) : null;

    public static string Describe(ushort id, ReadOnlySpan<byte> body)
    {
        try
        {
            var message = Parse(id, body);

            return message is null
                ? $"{Name(id)}({id}) raw[{body.Length}]={HexPreview(body)}"
                : $"{Name(id)}({id}) {Redacted(message)}";
        }
        catch (Exception error)
        {
            return $"{Name(id)}({id}) PARSE-FAIL {error.Message} raw={HexPreview(body)}";
        }
    }

    /// <summary>The message as JSON, credentials masked (<see cref="LogRedaction"/>).</summary>
    private static string Redacted(IMessage message)
    {
        var json = Json.Format(message);

        return LogRedaction.HasSecrets(message.Descriptor) ? LogRedaction.Json(json) : json;
    }

    private static Dictionary<string, MessageDescriptor> MessageDescriptorsByName()
    {
        return typeof(PacketType).Assembly.GetTypes()
            .Where(type => type.Name.EndsWith("Reflection") && type.IsAbstract && type.IsSealed)
            .Select(type => type.GetProperty("Descriptor", BindingFlags.Public | BindingFlags.Static)?.GetValue(null))
            .OfType<FileDescriptor>()
            .SelectMany(file => file.MessageTypes)
            .Where(message => message.ClrType is not null)
            .GroupBy(message => message.Name)
            .ToDictionary(group => group.Key, group => group.First());
    }

    private static ushort[] ComputeAutoReplies(ushort request)
    {
        var name = Name(request);
        if (!name.StartsWith(ClientPrefix))
        {
            return [];
        }

        var rest = name[ClientPrefix.Length..];
        var side = ServerSides.FirstOrDefault(candidate => rest.StartsWith(candidate + "_"));
        if (side is null)
        {
            return [];
        }

        var action = rest[(side.Length + 1)..];
        var cores = ReplyCores(action);
        var sides = new[] { side }.Concat(ServerSides.Where(other => other != side)).ToArray();

        foreach (var core in cores)
        {
            foreach (var replySide in sides)
            {
                if (RepliesFrom(replySide, core) is { } replies)
                {
                    return replies;
                }
            }
        }

        return [];
    }

    /// <summary>Candidate reply names (without the side prefix) for a request action, in preference order.</summary>
    private static List<string> ReplyCores(string action)
    {
        var cores = new List<string> { action };

        if (action.StartsWith("REQ_"))
        {
            cores.Add("ACK_" + action[4..]);
        }

        if (action.StartsWith("GET_"))
        {
            cores.Add(action[4..]);
        }

        if (action.Contains("REQUEST_"))
        {
            cores.Add(action.Replace("REQUEST_", "RESPONSE_"));
        }

        // chat lists: GET_WHISPER_LIST -> NOTIFY_GET_WHISPER_LIST
        cores.Add("NOTIFY_" + action);

        return cores;
    }

    private static ushort[]? RepliesFrom(string side, string core)
    {
        // Lists streamed as START [DATA...] END: an empty list is START + END.
        var start = ReceivedId($"{side}_CLIENT_{core}_START");
        var end = ReceivedId($"{side}_CLIENT_{core}_END");
        if (start != 0 && end != 0)
        {
            return [start, end];
        }

        if (ReceivedId($"{side}_CLIENT_{core}") is var single and not 0)
        {
            return [single];
        }

        if (ReceivedId($"{side}_CLIENT_{core}_DATA") is var data and not 0)
        {
            return [data];
        }

        return null;
    }

    /// <summary>The id of a packet name the client receives and we can build, or 0.</summary>
    private static ushort ReceivedId(string name)
    {
        var usable = IdByName.TryGetValue(name, out var id) && ClientRecv.Contains(id) && ParserById.ContainsKey(id);

        return usable ? id : (ushort)0;
    }

    private static string HexPreview(ReadOnlySpan<byte> body) =>
        Convert.ToHexString(body[..Math.Min(body.Length, DescribeHexLimit)]);
}
