using Mistgate.Updater.Live.Models;

namespace Mistgate.Updater.Protocol;

/// <summary>
/// The version of an installed client, from the build settings file it installs next to its content
/// (<c>Content/additional/buildversion.ini</c> below the client's game folder).
/// </summary>
public static class ClientBuildInfo
{
    /// <summary>Folder of the build settings file, relative to the client's game folder.</summary>
    private static readonly string[] SettingsFolder = ["Content", "additional"];

    public const string SettingsFileName = "buildversion.ini";

    /// <summary>How deep below an install folder <see cref="FindSettingsFile"/> looks for the game folder.</summary>
    private const int SearchDepth = 6;

    public static ClientVersion? ReadVersion(string exePath)
    {
        var binaries = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetFullPath(exePath)));
        var clientRoot = Path.GetDirectoryName(binaries);
        if (clientRoot is null)
        {
            return null;
        }

        return ReadVersionFromSettings(Path.Combine([clientRoot, .. SettingsFolder, SettingsFileName]));
    }

    /// <summary>
    /// The build settings file of the client installed in or below <paramref name="installDir"/> (the shallowest one when
    /// several match), or null.
    /// </summary>
    public static string? FindSettingsFile(string installDir)
    {
        if (!Directory.Exists(installDir))
        {
            return null;
        }

        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            MaxRecursionDepth = SearchDepth,
            IgnoreInaccessible = true,
            MatchCasing = MatchCasing.CaseInsensitive,
        };

        return Directory.EnumerateFiles(Path.GetFullPath(installDir), SettingsFileName, options)
            .Where(IsInSettingsFolder)
            .OrderBy(path => path.Count(c => c == Path.DirectorySeparatorChar))
            .ThenBy(path => path, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();
    }

    /// <summary>The client version written in a build settings file, or null when the file or a version part is missing.</summary>
    public static ClientVersion? ReadVersionFromSettings(string settingsPath)
    {
        if (!File.Exists(settingsPath))
        {
            return null;
        }

        var values = ReadValues(settingsPath);
        var major = values.GetValueOrDefault("MajorVersion");
        var minor = values.GetValueOrDefault("MinorVersion");
        var patch = values.GetValueOrDefault("PatchVersion");

        var text = $"{major}.{minor}.{patch}";

        return ClientVersion.TryParse(text, out var version) ? version : null;
    }

    /// <summary>The key=value lines of a build settings file (first occurrence wins, keys case-insensitive).</summary>
    public static IReadOnlyDictionary<string, string> ReadValues(string settingsPath)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in File.ReadLines(settingsPath))
        {
            var parts = line.Split('=', 2);
            if (parts.Length == 2)
            {
                values.TryAdd(parts[0].Trim(), parts[1].Trim());
            }
        }

        return values;
    }

    private static bool IsInSettingsFolder(string path)
    {
        var additional = Path.GetDirectoryName(path);
        var content = Path.GetDirectoryName(additional);

        return string.Equals(Path.GetFileName(additional), SettingsFolder[1], StringComparison.OrdinalIgnoreCase)
            && string.Equals(Path.GetFileName(content), SettingsFolder[0], StringComparison.OrdinalIgnoreCase);
    }
}
