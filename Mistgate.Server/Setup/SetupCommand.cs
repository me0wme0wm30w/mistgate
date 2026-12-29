using System.Text.Json;
using Mistgate.Server.Readiness;
using Mistgate.Updater.Protocol;

namespace Mistgate.Server.Setup;

/// <summary>
/// <c>Mistgate.Server setup --client &lt;client install folder&gt; [--host &lt;address&gt;] [--point-client]</c>: reads the version
/// of the installed client and writes it to appsettings.local.json (created, or merged keeping every other value), with
/// --host also Mistgate:PublicHost; with --point-client it points the client's ServerInfoURL at this server (a copy of the
/// original file is kept next to it). Then prints the startup checklist of what is still missing, and exits.
/// </summary>
public static class SetupCommand
{
    public const string Name = "setup";

    private const int Succeeded = 0;
    private const int Failed = 1;
    private const int UsageError = 2;
    private const string LoopbackHost = "127.0.0.1";

    private const string Usage =
        "usage: Mistgate.Server setup --client <client install folder> [--host <address>] [--point-client]";

    public static async Task<int> RunAsync(string[] args)
    {
        var options = Parse(args, Directory.GetCurrentDirectory(), OperatorConfiguration.GameDataDir);
        if (options is null)
        {
            Console.Error.WriteLine(Usage);
            return UsageError;
        }

        return await RunAsync(options, Console.Out);
    }

    /// <summary>The options of a command line, or null when it is not valid.</summary>
    public static SetupOptions? Parse(string[] args, string contentRoot, string gameDataDir)
    {
        string? client = null;
        string? host = null;
        var pointClient = false;
        var overrides = new List<string>();

        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--client" when i + 1 < args.Length:
                    client = args[++i];
                    break;
                case "--host" when i + 1 < args.Length:
                    host = args[++i];
                    break;
                case "--point-client":
                    pointClient = true;
                    break;
                default:
                    if (!args[i].StartsWith("--Mistgate:", StringComparison.OrdinalIgnoreCase))
                    {
                        return null;
                    }

                    overrides.Add(args[i]);
                    break;
            }
        }

        return string.IsNullOrWhiteSpace(client) || host is { Length: 0 }
            ? null
            : new SetupOptions(client, host, pointClient, contentRoot, gameDataDir, overrides);
    }

    public static async Task<int> RunAsync(SetupOptions options, TextWriter output)
    {
        var settingsFile = ClientBuildInfo.FindSettingsFile(options.ClientDir);
        if (settingsFile is null)
        {
            output.WriteLine(
                $"setup: no client build settings file (Content/additional/{ClientBuildInfo.SettingsFileName}) "
                + $"found in or below {Path.GetFullPath(options.ClientDir)}; pass the client's install folder");
            return Failed;
        }

        if (ClientBuildInfo.ReadVersionFromSettings(settingsFile) is not { } version)
        {
            output.WriteLine($"setup: {settingsFile} has no complete MajorVersion / MinorVersion / PatchVersion");
            return Failed;
        }

        output.WriteLine($"setup: client {version} ({settingsFile})");

        if (!WriteLocalSettings(options, version.ToString(), output))
        {
            return Failed;
        }

        var config = OperatorConfiguration.Read(options.ContentRoot, options.Overrides);
        if (options.PointClient && !PointClient(settingsFile, options.Host ?? LoopbackHost, config.HttpPort, output))
        {
            return Failed;
        }

        OperatorConfiguration.ApplyInstalledData(config, options.GameDataDir);
        var hasAdmin = await AdminAccountProbe.ExistsOfflineAsync(config);
        var problems = ReadinessCheck.Run(new ReadinessContext(config, options.GameDataDir, hasAdmin));

        foreach (var line in ReadinessReport.Lines(problems))
        {
            output.WriteLine(line);
        }

        return Succeeded;
    }

    private static bool WriteLocalSettings(SetupOptions options, string version, TextWriter output)
    {
        var path = Path.Combine(options.ContentRoot, OperatorConfiguration.LocalFileName);

        try
        {
            var local = LocalSettingsFile.Load(path);
            local.SetClientVersion(version);
            if (options.Host is { } host)
            {
                local.SetString("PublicHost", host);
            }

            local.Save();

            var changes = options.Host is null
                ? $"ClientVersions <- {version}"
                : $"ClientVersions <- {version}, PublicHost <- {options.Host}";
            output.WriteLine($"setup: {(local.Existed ? "updated" : "created")} {Path.GetFullPath(path)} ({changes})");

            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException
                                              or JsonException)
        {
            output.WriteLine($"setup: cannot update {path}: {exception.Message}");
            return false;
        }
    }

    private static bool PointClient(string settingsFile, string host, int httpPort, TextWriter output)
    {
        var url = ClientServerInfoPointer.ServerInfoUrl(host, httpPort);

        try
        {
            if (ClientServerInfoPointer.Point(settingsFile, url) is not { } previous)
            {
                output.WriteLine($"setup: {settingsFile} has no ServerInfoURL line; the client was not changed");
                return false;
            }

            output.WriteLine($"setup: client ServerInfoURL {previous} -> {url}");
            output.WriteLine($"setup: original kept as {settingsFile}{ClientServerInfoPointer.BackupSuffix}");

            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            output.WriteLine($"setup: cannot change {settingsFile}: {exception.Message}");
            return false;
        }
    }
}
