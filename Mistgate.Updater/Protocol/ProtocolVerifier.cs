using Mistgate.Config;
using Mistgate.Updater.Live.Models;
using Mistgate.Updater.Protocol.Enums;
using Mistgate.Updater.Protocol.Models;

namespace Mistgate.Updater.Protocol;

/// <summary>
/// Compares the protocol of the client at <see cref="UpdaterSettings.ClientExePath"/> with the server's. That client must already be
/// the live version: an older install would compare the old protocol and prove nothing.
/// </summary>
public sealed class ProtocolVerifier(UpdaterSettings settings) : IProtocolVerifier
{
    public ProtocolVerdict Verify(ClientVersion liveVersion)
    {
        var exe = settings.ClientExePath;

        if (exe.Length == 0)
        {
            return ProtocolVerdict.Unavailable("Mistgate:Updater:ClientExePath is not set, so the new protocol cannot be checked");
        }

        if (!File.Exists(exe))
        {
            return ProtocolVerdict.Unavailable($"the client executable {exe} does not exist");
        }

        var installed = ClientBuildInfo.ReadVersion(exe);
        if (installed != liveVersion)
        {
            var found = installed?.ToString() ?? "of unknown version";

            return ProtocolVerdict.Unavailable($"the client at {exe} is {found}, not {liveVersion}; update it first");
        }

        var client = ClientProtocolReader.Read(File.ReadAllBytes(exe));
        if (client.Count == 0)
        {
            return ProtocolVerdict.Unavailable($"no protocol definitions found in {exe}");
        }

        var differences = ProtocolComparer.Compare(client, CompiledProtocol.Load());
        if (differences.Count > 0)
        {
            var detail = $"{differences.Count} protocol difference(s) in client {liveVersion}";

            return new ProtocolVerdict(ProtocolStatus.Differs, detail, differences);
        }

        return new ProtocolVerdict(ProtocolStatus.Unchanged, $"client {liveVersion}: {client.Count} protocol files match the server", []);
    }
}
