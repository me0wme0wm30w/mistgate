using System.Reflection;
using Mistgate.Protocol;

namespace Mistgate.Net.Handling;

/// <summary>
/// Discovers every [Packet] handler in the given (host) assembly and validates it against the packet map
/// (request message type must match what the client sends for that id). Every client request id of the protocol
/// (PacketType values named CLIENT_*) must have a handler and a message type; the gaps are reported in
/// <see cref="Unhandled"/> / <see cref="Problems"/> and logged as errors at startup so none can hide.
/// </summary>
public sealed class HandlerCatalog
{
    private const string ClientPrefix = "CLIENT_";
    private const string FrontPrefix = "CLIENT_FRONT_";

    public HandlerCatalog(Assembly handlerAssembly)
    {
        var front = new Dictionary<ushort, Type>();
        var gateway = new Dictionary<ushort, Type>();
        var problems = new List<string>();

        foreach (var type in handlerAssembly.GetTypes())
        {
            if (type.IsAbstract || !typeof(IPacketHandler).IsAssignableFrom(type))
            {
                continue;
            }

            Register(type, front, gateway, problems);
        }

        Front = front;
        Gateway = gateway;

        var clientIds = ClientRequestIds();
        Unhandled = clientIds.Where(packet => !HandlersFor((ushort)packet, front, gateway).ContainsKey((ushort)packet))
            .ToList();

        if (Unhandled.Count > 0)
        {
            problems.Add($"{Unhandled.Count} of {clientIds.Count} client request ids have no handler: "
                + Describe(Unhandled));
        }

        var untyped = clientIds.Where(packet => PacketRegistry.TypeOf((ushort)packet) is null).ToList();
        if (untyped.Count > 0)
        {
            problems.Add($"{untyped.Count} client request ids have no message type in packetmap.json: "
                + Describe(untyped));
        }

        Problems = problems;
    }

    public IReadOnlyDictionary<ushort, Type> Front { get; }

    public IReadOnlyDictionary<ushort, Type> Gateway { get; }

    public IReadOnlyList<string> Problems { get; }

    /// <summary>
    /// CLIENT_* PacketType ids without a [Packet] handler (the router would fall back to an empty auto-reply).
    /// </summary>
    public IReadOnlyList<PacketType> Unhandled { get; }

    /// <summary>
    /// Every client -> server request id of the protocol: the PacketType values whose original name starts with CLIENT_.
    /// </summary>
    public static IReadOnlyList<PacketType> ClientRequestIds()
    {
        return Enum.GetValues<PacketType>()
            .Distinct()
            .Where(packet => PacketRegistry.Name((ushort)packet).StartsWith(ClientPrefix))
            .ToList();
    }

    /// <summary>
    /// CLIENT_FRONT_* arrives on the Front socket; everything else on the Gateway (which fronts lobby/game/world/chat).
    /// </summary>
    public static Listener ListenerFor(ushort id)
    {
        return PacketRegistry.Name(id).StartsWith(FrontPrefix) ? Listener.Front : Listener.Gateway;
    }

    private static void Register(
        Type handlerType,
        Dictionary<ushort, Type> front,
        Dictionary<ushort, Type> gateway,
        List<string> problems)
    {
        if (handlerType.GetCustomAttribute<PacketAttribute>() is not { } attribute)
        {
            problems.Add($"{handlerType.Name}: missing [Packet]");
            return;
        }

        var id = (ushort)attribute.Request;
        var requestType = handlerType.BaseType is { IsGenericType: true } baseType
            ? baseType.GetGenericArguments()[0]
            : null;
        var expected = PacketRegistry.TypeOf(id);

        if (expected is not null && requestType != expected)
        {
            problems.Add($"{handlerType.Name}: {PacketRegistry.Name(id)} carries {expected.Name}, "
                + $"handler takes {requestType?.Name}");
        }

        var target = HandlersFor(id, front, gateway);
        if (!target.TryAdd(id, handlerType))
        {
            problems.Add($"{handlerType.Name}: duplicate handler for {PacketRegistry.Name(id)} "
                + $"(also {target[id].Name})");
        }
    }

    private static Dictionary<ushort, Type> HandlersFor(
        ushort id,
        Dictionary<ushort, Type> front,
        Dictionary<ushort, Type> gateway)
    {
        return ListenerFor(id) == Listener.Front ? front : gateway;
    }

    private static string Describe(IEnumerable<PacketType> packets)
    {
        return string.Join(", ", packets.Select(packet => $"{PacketRegistry.Name((ushort)packet)}({(ushort)packet})"));
    }
}
