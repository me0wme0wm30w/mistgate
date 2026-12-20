using Mistgate.Updater.Live.Models;

namespace Mistgate.Updater.Protocol;

/// <summary>
/// The version of an installed client, from the build settings file it installs next to its content.
/// </summary>
public static class ClientBuildInfo
{
    public static ClientVersion? ReadVersion(string exePath)
    {
        var binaries = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetFullPath(exePath)));
        var clientRoot = Path.GetDirectoryName(binaries);
        if (clientRoot is null)
        {
            return null;
        }

        var ini = Path.Combine(clientRoot, "Content", "additional", "buildversion.ini");
        if (!File.Exists(ini))
        {
            return null;
        }

        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in File.ReadLines(ini))
        {
            var parts = line.Split('=', 2);
            if (parts.Length == 2)
            {
                values.TryAdd(parts[0].Trim(), parts[1].Trim());
            }
        }

        var major = values.GetValueOrDefault("MajorVersion");
        var minor = values.GetValueOrDefault("MinorVersion");
        var patch = values.GetValueOrDefault("PatchVersion");

        var text = $"{major}.{minor}.{patch}";

        return ClientVersion.TryParse(text, out var version) ? version : null;
    }
}
