using Mistgate.Updater.Live.Models;
using Mistgate.Updater.Protocol;

namespace Mistgate.Server.Setup;

/// <summary>
/// What the setup command reads from an installed client: its build settings file, version, the official bootstrap document URL
/// it was configured with (from the copy kept by <see cref="ClientServerInfoPointer"/> once the client points at this server;
/// empty when the client already points at a server of this kind and no such copy exists),
/// its downloaded content paks folder and its executable (the largest one; empty when not found).
/// </summary>
public sealed record ClientInstall(
    string SettingsFile,
    ClientVersion Version,
    string OfficialServerInfoUrl,
    string PaksDir,
    string ExePath)
{
    private const string ServerInfoKey = "ServerInfoURL";

    /// <summary>The client installed in or below <paramref name="installDir"/>, or null with the reason in <paramref name="error"/>.</summary>
    public static ClientInstall? Find(string installDir, out string error)
    {
        var settingsFile = ClientBuildInfo.FindSettingsFile(installDir);
        if (settingsFile is null)
        {
            error = $"no client build settings file (Content/additional/{ClientBuildInfo.SettingsFileName}) found in or below "
                + $"{Path.GetFullPath(installDir)}; pass the client's install folder";
            return null;
        }

        if (ClientBuildInfo.ReadVersionFromSettings(settingsFile) is not { } version)
        {
            error = $"{settingsFile} has no complete MajorVersion / MinorVersion / PatchVersion";
            return null;
        }

        // the settings file sits in <client>/Content/additional
        var root = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(settingsFile))) ?? "";

        error = "";
        return new ClientInstall(settingsFile, version, OfficialUrl(settingsFile), FindPaksDir(root), FindExe(root));
    }

    private static string OfficialUrl(string settingsFile)
    {
        var original = settingsFile + ClientServerInfoPointer.BackupSuffix;
        var source = File.Exists(original) ? original : settingsFile;

        var url = ClientBuildInfo.ReadValues(source).GetValueOrDefault(ServerInfoKey, "").Trim().Trim('"');

        return IsThisServerKind(url) ? "" : url;
    }

    /// <summary>The bootstrap URL of a server like this one (<see cref="ClientServerInfoPointer.ServerInfoUrl"/>), on any host.</summary>
    private static bool IsThisServerKind(string url)
    {
        return Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttp
            && new Uri(ClientServerInfoPointer.ServerInfoUrl("localhost", 80)).AbsolutePath == uri.AbsolutePath;
    }

    private static string FindPaksDir(string root)
    {
        var patches = Path.Combine(root, "Patches");

        return Directory.Exists(patches) ? patches : "";
    }

    private static string FindExe(string root)
    {
        var binaries = Path.Combine(root, "Binaries", "Win64");
        if (!Directory.Exists(binaries))
        {
            return "";
        }

        // the game itself is by far the largest executable next to its helpers
        return Directory.GetFiles(binaries, "*.exe").MaxBy(exe => new FileInfo(exe).Length) ?? "";
    }
}
