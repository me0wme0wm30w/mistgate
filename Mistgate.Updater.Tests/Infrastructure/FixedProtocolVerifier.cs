using Mistgate.Updater.Live.Models;
using Mistgate.Updater.Protocol;
using Mistgate.Updater.Protocol.Models;

namespace Mistgate.Updater.Tests.Infrastructure;

/// <summary>A protocol check with a preset outcome, standing in for comparing a real client.</summary>
public sealed class FixedProtocolVerifier(ProtocolVerdict verdict) : IProtocolVerifier
{
    public List<ClientVersion> Checked { get; } = [];

    public ProtocolVerdict Verify(ClientVersion liveVersion)
    {
        Checked.Add(liveVersion);

        return verdict;
    }
}
