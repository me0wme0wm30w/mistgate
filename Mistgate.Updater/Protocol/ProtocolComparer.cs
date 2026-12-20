using Google.Protobuf.Reflection;

namespace Mistgate.Updater.Protocol;

/// <summary>
/// Compares two protocol definition sets by meaning: message, field, enum and value names, numbers, types and labels. Options
/// (e.g. the server's C# namespace), JSON names and source info do not count; protobuf's own well-known files are skipped.
/// </summary>
public static class ProtocolComparer
{
    private const string WellKnownPrefix = "google/protobuf/";

    /// <summary>One line per difference, e.g. "info_item.proto: message ITEM_INFO changed"; empty when both sets match.</summary>
    public static IReadOnlyList<string> Compare(
        IReadOnlyDictionary<string, FileDescriptorProto> client,
        IReadOnlyDictionary<string, FileDescriptorProto> server)
    {
        var differences = new List<string>();
        var names = client.Keys
            .Union(server.Keys)
            .Where(n => !n.StartsWith(WellKnownPrefix, StringComparison.Ordinal))
            .Order(StringComparer.Ordinal);

        foreach (var name in names)
        {
            if (!server.TryGetValue(name, out var serverFile))
            {
                differences.Add($"{name}: new in the client");
            }
            else if (!client.TryGetValue(name, out var clientFile))
            {
                differences.Add($"{name}: no longer in the client");
            }
            else
            {
                var normalizedClient = DescriptorNormalizer.Normalize(clientFile);
                var normalizedServer = DescriptorNormalizer.Normalize(serverFile);

                differences.AddRange(CompareFile(name, normalizedClient, normalizedServer));
            }
        }

        return differences;
    }

    private static IEnumerable<string> CompareFile(string name, FileDescriptorProto client, FileDescriptorProto server)
    {
        if (client.Equals(server))
        {
            yield break;
        }

        var messages = CompareTypes(
            name,
            "message",
            client.MessageType.ToDictionary(m => m.Name),
            server.MessageType.ToDictionary(m => m.Name));

        var enums = CompareTypes(
            name,
            "enum",
            client.EnumType.ToDictionary(e => e.Name),
            server.EnumType.ToDictionary(e => e.Name));

        var types = messages.Concat(enums).ToList();

        if (types.Count == 0)
        {
            yield return $"{name}: package, imports or services changed";
        }

        foreach (var line in types)
        {
            yield return line;
        }
    }

    private static IEnumerable<string> CompareTypes<T>(string file, string kind, Dictionary<string, T> client, Dictionary<string, T> server)
    {
        foreach (var typeName in client.Keys.Union(server.Keys).Order(StringComparer.Ordinal))
        {
            if (!server.TryGetValue(typeName, out var serverType))
            {
                yield return $"{file}: {kind} {typeName} added";
            }
            else if (!client.TryGetValue(typeName, out var clientType))
            {
                yield return $"{file}: {kind} {typeName} removed";
            }
            else if (!Equals(clientType, serverType))
            {
                yield return $"{file}: {kind} {typeName} changed";
            }
        }
    }
}
