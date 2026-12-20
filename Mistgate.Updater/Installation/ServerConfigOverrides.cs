using Mistgate.Config;
using Mistgate.Updater.Installation.Models;

namespace Mistgate.Updater.Installation;

/// <summary>
/// Makes the server announce what is installed: the installed client version goes first in ServerConfig.ClientVersions (configured
/// versions stay listed: they speak the same, verified protocol) and its patch location replaces ServerConfig.PatchRootUrl and
/// ServerConfig.PatchSubPath.
/// </summary>
public static class ServerConfigOverrides
{
    public static void Apply(ServerConfig cfg, InstalledData installed)
    {
        var others = cfg.ClientVersions
            .Where(version => version != installed.ClientVersion)
            .Distinct();

        cfg.ClientVersions = [installed.ClientVersion, .. others];
        cfg.PatchRootUrl = installed.PatchRootUrl;
        cfg.PatchSubPath = installed.PatchSubPath;
    }
}
