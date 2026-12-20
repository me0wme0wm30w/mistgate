using Mistgate.Updater.Installation.Models;
using Mistgate.Updater.Live.Models;
using Mistgate.Updater.Policy.Enums;
using Mistgate.Updater.Policy.Models;
using Mistgate.Updater.Protocol.Enums;
using Mistgate.Updater.Protocol.Models;

namespace Mistgate.Updater.Policy;

/// <summary>
/// When to follow the live game:
/// <list type="bullet">
/// <item>same client version, new data revision or patch path: apply;</item>
/// <item>new client version: apply only when its protocol is verified unchanged, otherwise keep everything as installed;</item>
/// <item>a live client older than the installed one: keep.</item>
/// </list>
/// </summary>
public static class UpdatePolicy
{
    /// <summary>A newer client is live: its protocol must be verified before <see cref="Decide"/>.</summary>
    public static bool IsNewClient(InstalledData installed, LiveRelease live)
    {
        return live.Version > ClientVersion.Parse(installed.ClientVersion);
    }

    public static UpdatePlan Decide(InstalledData installed, LiveRelease live, ProtocolVerdict? protocol)
    {
        var installedVersion = ClientVersion.Parse(installed.ClientVersion);
        var tables = TablesDiffer(installed, live);

        if (live.Version < installedVersion)
        {
            var reason = $"the live client {live.Version} is older than the installed {installedVersion}";

            return new UpdatePlan(UpdateDecision.Keep, false, reason);
        }

        if (live.Version > installedVersion)
        {
            if (protocol is not { Status: ProtocolStatus.Unchanged })
            {
                var why = protocol?.Detail ?? "its protocol was not checked";
                return new UpdatePlan(UpdateDecision.Keep, false, $"client {live.Version} is live but stays unapplied: {why}");
            }

            var reason = $"client {installedVersion} -> {live.Version}, protocol verified unchanged";

            return new UpdatePlan(UpdateDecision.Apply, tables, reason);
        }

        var samePath = string.Equals(installed.PatchSubPath.Trim('/'), live.Location.SubPath.Trim('/'), StringComparison.OrdinalIgnoreCase);
        if (!tables && samePath)
        {
            var reason = $"client {installedVersion}, data revision {installed.DataRevision} is current";

            return new UpdatePlan(UpdateDecision.UpToDate, false, reason);
        }

        return new UpdatePlan(
            UpdateDecision.Apply,
            tables,
            $"client {installedVersion}: data revision {installed.DataRevision} -> {live.DataInfo.Revision}, " +
            $"patch path {live.Location.SubPath}");
    }

    /// <summary>The live tables differ from the installed ones: another revision, or any listed csv with another md5.</summary>
    private static bool TablesDiffer(InstalledData installed, LiveRelease live)
    {
        if (installed.DataRevision != live.DataInfo.Revision)
        {
            return true;
        }

        foreach (var (name, md5) in live.DataInfo.FilesByName())
        {
            if (!installed.Tables.TryGetValue(name, out var installedMd5) || installedMd5 != md5)
            {
                return true;
            }
        }

        return false;
    }
}
