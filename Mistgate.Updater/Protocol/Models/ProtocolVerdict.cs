using Mistgate.Updater.Protocol.Enums;

namespace Mistgate.Updater.Protocol.Models;

/// <summary>A protocol comparison: its status, a one-line explanation and the individual differences (empty unless it differs).</summary>
public sealed record ProtocolVerdict(ProtocolStatus Status, string Detail, IReadOnlyList<string> Differences)
{
    public static ProtocolVerdict Unavailable(string detail) => new(ProtocolStatus.ClientUnavailable, detail, []);
}
