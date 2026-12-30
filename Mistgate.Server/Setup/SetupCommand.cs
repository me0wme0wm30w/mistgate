using System.Text.Json;
using Mistgate.Server.Harvest;
using Mistgate.Server.Readiness;

namespace Mistgate.Server.Setup;

/// <summary>
/// <c>Mistgate.Server setup --client &lt;client install folder&gt; [--host &lt;address&gt;] [--point-client]
/// [--pak-key-file &lt;file&gt; | --pak-key &lt;hex&gt;] [--env-url &lt;url&gt;]</c>: reads the version of the installed client and writes it to
/// appsettings.local.json (created, or merged keeping every other value), with --host also Mistgate:PublicHost; with
/// --point-client it points the client's ServerInfoURL at this server (a copy of the original file is kept next to it). With a
/// pak key it also turns the client data updater on (bootstrap URL, paks folder and executable read from the client) and
/// harvests the game data right away (<see cref="GameDataHarvest"/>). Then prints the startup checklist, and exits.
/// </summary>
public static class SetupCommand
{
    public const string Name = "setup";

    private const int Succeeded = 0;
    private const int Failed = 1;
    private const int UsageError = 2;
    private const string LoopbackHost = "127.0.0.1";

    private const string Usage =
        "usage: Mistgate.Server setup --client <client install folder> [--host <address>] [--point-client] "
        + "[--pak-key-file <file> | --pak-key <hex>] [--env-url <official bootstrap URL>]";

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
        string? pakKey = null;
        string? pakKeyFile = null;
        string? envUrl = null;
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
                case "--pak-key" when i + 1 < args.Length:
                    pakKey = args[++i];
                    break;
                case "--pak-key-file" when i + 1 < args.Length:
                    pakKeyFile = Path.GetFullPath(args[++i]);
                    break;
                case "--env-url" when i + 1 < args.Length:
                    envUrl = args[++i];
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

        return string.IsNullOrWhiteSpace(client) || host is { Length: 0 } || (pakKey is not null && pakKeyFile is not null)
            ? null
            : new SetupOptions(client, host, pointClient, pakKey, pakKeyFile, envUrl, contentRoot, gameDataDir, overrides);
    }

    public static async Task<int> RunAsync(SetupOptions options, TextWriter output)
    {
        if (ClientInstall.Find(options.ClientDir, out var error) is not { } client)
        {
            output.WriteLine($"setup: {error}");
            return Failed;
        }

        output.WriteLine($"setup: client {client.Version} ({client.SettingsFile})");

        if (options.EnvUrl is { } envUrl)
        {
            client = client with { OfficialServerInfoUrl = envUrl };
        }

        if (options.Harvest && client.OfficialServerInfoUrl.Length == 0)
        {
            output.WriteLine(
                $"setup: {client.SettingsFile} holds no official ServerInfoURL (it already points at a server and no "
                + $"{ClientServerInfoPointer.BackupSuffix} copy of the original exists): pass --env-url <official bootstrap URL>");
            return Failed;
        }

        var prefix = await FindBootstrapPrefixAsync(options, client, output);
        if (!WriteLocalSettings(options, client, prefix, output))
        {
            return Failed;
        }

        var config = OperatorConfiguration.Read(options.ContentRoot, options.Overrides);
        if (options.PointClient && !PointClient(client.SettingsFile, options.Host ?? LoopbackHost, config.HttpPort, output))
        {
            return Failed;
        }

        var harvested = !options.Harvest || await GameDataHarvest.RunAsync(config, options.GameDataDir, output);
        await CheckCommand.PrintAsync(config, options.GameDataDir, output);

        return harvested ? Succeeded : Failed;
    }

    /// <summary>
    /// When Mistgate:BootstrapFieldPrefix is not set yet and the official bootstrap URL is known: the prefix that document uses,
    /// or null.
    /// </summary>
    private static async Task<string?> FindBootstrapPrefixAsync(SetupOptions options, ClientInstall client, TextWriter output)
    {
        var current = OperatorConfiguration.Read(options.ContentRoot, options.Overrides).BootstrapFieldPrefix;
        if (!ReadinessCheck.IsUnset(current) || client.OfficialServerInfoUrl.Length == 0)
        {
            return null;
        }

        var prefix = await BootstrapPrefixProbe.FindAsync(client.OfficialServerInfoUrl, CancellationToken.None);
        if (prefix is null)
        {
            output.WriteLine(
                $"setup: could not read the field prefix from {client.OfficialServerInfoUrl}; set BootstrapFieldPrefix yourself");
        }

        return prefix;
    }

    private static bool WriteLocalSettings(SetupOptions options, ClientInstall client, string? prefix, TextWriter output)
    {
        var path = Path.Combine(options.ContentRoot, OperatorConfiguration.LocalFileName);

        try
        {
            var local = LocalSettingsFile.Load(path);
            List<string> changes = [$"ClientVersions <- {client.Version}"];
            local.SetClientVersion(client.Version.ToString());
            if (options.Host is { } host)
            {
                local.SetString("PublicHost", host);
                changes.Add($"PublicHost <- {host}");
            }

            if (prefix is not null)
            {
                local.SetString("BootstrapFieldPrefix", prefix);
                changes.Add($"BootstrapFieldPrefix <- {prefix}");
            }

            if (options.Harvest)
            {
                SetUpdater(local, options, client);
                changes.Add("Updater on");
            }

            local.Save();
            output.WriteLine(
                $"setup: {(local.Existed ? "updated" : "created")} {Path.GetFullPath(path)} ({string.Join(", ", changes)})");

            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException
                                              or JsonException)
        {
            output.WriteLine($"setup: cannot update {path}: {exception.Message}");
            return false;
        }
    }

    /// <summary>The updater follows the live game at every start, from what the client tells: keep the key out of git.</summary>
    private static void SetUpdater(LocalSettingsFile local, SetupOptions options, ClientInstall client)
    {
        local.SetUpdaterValue("Enabled", true);
        local.SetUpdaterValue("NavMesh", true);
        local.SetUpdaterValue("EnvUrl", client.OfficialServerInfoUrl);
        local.SetUpdaterValue(options.PakKeyFile is null ? "PakAesKey" : "PakAesKeyFile", options.PakKeyFile ?? options.PakKey ?? "");
        if (client.PaksDir.Length > 0)
        {
            local.SetUpdaterValue("LocalPaksDir", client.PaksDir);
        }

        if (client.ExePath.Length > 0)
        {
            local.SetUpdaterValue("ClientExePath", client.ExePath);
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
