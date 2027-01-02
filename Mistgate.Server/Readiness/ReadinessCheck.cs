using Mistgate.Config;

namespace Mistgate.Server.Readiness;

/// <summary>
/// The startup checklist: everything an operator has to supply before clients can play on this server (game data, the
/// client-specific settings, the updater's inputs, the first admin account). Reads files and settings only; never throws.
/// See docs/setup.md, "Troubleshooting".
/// </summary>
public static class ReadinessCheck
{
    /// <summary>Tables the server cannot start without (character creation, stages, the packet cipher key).</summary>
    public static readonly IReadOnlyList<string> RequiredTables = ["CLASS_CREATE", "STAGE", "STRING_BUILTIN"];

    private const string SetupHint = "docs/setup.md";
    private const string SetupCommandHint = "run \"Mistgate.Server setup --client <client install folder>\"";
    private const string HarvestHint =
        "run \"Mistgate.Server setup --client <client install folder> --pak-key-file <file>\" (or \"harvest\" once set up)";
    private const string LoopbackHost = "127.0.0.1";
    private const int PacketKeyHexLength = 32;

    public static IReadOnlyList<ReadinessProblem> Run(ReadinessContext context)
    {
        var problems = new List<ReadinessProblem>();

        CheckGameData(context.GameDataDir, problems);
        CheckNetworkAndCipher(context.Config, problems);
        CheckClientSettings(context.Config, problems);
        CheckUpdater(context.Config.Updater, problems);
        CheckAdmin(context, problems);

        return problems;
    }

    /// <summary>
    /// True when a setting still holds nothing usable: empty, or the &lt;placeholder&gt; of appsettings.local.example.json.
    /// </summary>
    public static bool IsUnset(string? value)
    {
        return string.IsNullOrWhiteSpace(value) || value.Contains('<');
    }

    private static void CheckNetworkAndCipher(ServerConfig config, List<ReadinessProblem> problems)
    {
        var ports = new (string Name, int Value)[]
        {
            ("HttpPort", config.HttpPort),
            ("FrontPort", config.FrontPort),
            ("GatewayPort", config.GatewayPort),
        };

        var invalid = ports.Where(port => port.Value is < 1 or > 65535).Select(port => $"{port.Name}={port.Value}").ToList();
        if (invalid.Count > 0)
        {
            problems.Add(new ReadinessProblem(
                ReadinessLevel.Fatal,
                $"invalid listener port ({string.Join(", ", invalid)}): ports must be between 1 and 65535",
                "set Mistgate:HttpPort, Mistgate:FrontPort, and Mistgate:GatewayPort to valid TCP ports (1-65535)"));
        }

        var duplicates = ports
            .Where(port => port.Value is >= 1 and <= 65535)
            .GroupBy(port => port.Value)
            .Where(group => group.Count() > 1)
            .Select(group => $"{string.Join(" and ", group.Select(item => item.Name))} both use {group.Key}")
            .ToList();
        if (duplicates.Count > 0)
        {
            problems.Add(new ReadinessProblem(
                ReadinessLevel.Fatal,
                $"duplicate listener port ({string.Join("; ", duplicates)}): each service needs its own port",
                "assign distinct TCP ports to Mistgate:HttpPort, Mistgate:FrontPort, and Mistgate:GatewayPort"));
        }

        if (string.IsNullOrWhiteSpace(config.PacketKeyHex))
        {
            return;
        }

        var trimmed = config.PacketKeyHex.Trim();
        if (trimmed.Length != PacketKeyHexLength || !trimmed.All(Uri.IsHexDigit))
        {
            problems.Add(new ReadinessProblem(
                ReadinessLevel.Fatal,
                "Mistgate:PacketKeyHex is not 32 hex characters: packet encryption cannot initialize",
                "set Mistgate:PacketKeyHex to a 32-character hex AES-128 key, or leave it empty to derive it from STRING_BUILTIN"));
        }
    }

    private static void CheckGameData(string gameDataDir, List<ReadinessProblem> problems)
    {
        var tables = Path.Combine(gameDataDir, "tables");
        if (!HasFiles(tables, "*.csv"))
        {
            problems.Add(new ReadinessProblem(
                ReadinessLevel.Fatal,
                $"game data tables missing: {tables} holds no .csv tables",
                $"{HarvestHint}; {SetupHint}, \"Game data\""));
        }
        else
        {
            var missing = RequiredTables.Where(table => !File.Exists(Path.Combine(tables, table + ".csv"))).ToList();
            if (missing.Count > 0)
            {
                problems.Add(new ReadinessProblem(
                    ReadinessLevel.Fatal,
                    $"game data tables incomplete: {string.Join(", ", missing.Select(table => table + ".csv"))} missing in {tables}",
                    "export the complete table set from your client (an older or partial export is not enough)"));
            }
        }

        var navmesh = Path.Combine(gameDataDir, "navmesh");
        if (!HasFiles(navmesh, "*.bin"))
        {
            problems.Add(new ReadinessProblem(
                ReadinessLevel.Notice,
                $"navmesh missing: {navmesh} holds no .bin files (monsters walk in straight lines, ground height is guessed)",
                $"{HarvestHint}; {SetupHint}, \"Game data\""));
        }
    }

    private static void CheckClientSettings(ServerConfig config, List<ReadinessProblem> problems)
    {
        if (config.ClientVersions.Count == 0 || config.ClientVersions.All(IsUnset))
        {
            problems.Add(new ReadinessProblem(
                ReadinessLevel.Error,
                "Mistgate:ClientVersions is empty: no client version is accepted",
                $"{SetupCommandHint}, or add your client's version (Major.Minor.Patch) to appsettings.local.json"));
        }

        if (IsUnset(config.BootstrapFieldPrefix))
        {
            problems.Add(new ReadinessProblem(
                ReadinessLevel.Error,
                "Mistgate:BootstrapFieldPrefix is not set: clients will not find the version check",
                $"{SetupCommandHint} (it reads the prefix from the official bootstrap document), or set it in appsettings.local.json"));
        }

        if (IsUnset(config.PatchRootUrl) || IsUnset(config.PatchSubPath))
        {
            problems.Add(new ReadinessProblem(
                ReadinessLevel.Error,
                "Mistgate:PatchRootUrl / PatchSubPath not set: clients cannot check their content patches",
                $"{HarvestHint}: the updater fills them in"));
        }

        if (IsUnset(config.PublicHost))
        {
            problems.Add(new ReadinessProblem(
                ReadinessLevel.Error,
                "Mistgate:PublicHost is not set: clients are not told where to connect",
                "set it to the address players connect to, or 127.0.0.1 for this machine only"));
        }
        else if (config.PublicHost == LoopbackHost)
        {
            problems.Add(new ReadinessProblem(
                ReadinessLevel.Notice,
                $"Mistgate:PublicHost is {LoopbackHost}: only clients on this machine can connect",
                "set it to the address players connect to (\"setup --host <address>\" does it)"));
        }
    }

    private static void CheckUpdater(UpdaterSettings updater, List<ReadinessProblem> problems)
    {
        if (!updater.Enabled)
        {
            return;
        }

        if (IsUnset(updater.EnvUrl))
        {
            problems.Add(new ReadinessProblem(
                ReadinessLevel.Error,
                "updater enabled but Mistgate:Updater:EnvUrl is not set: it will not run",
                "set it to the official bootstrap document URL your client is configured with"));
        }

        if (PakKeyProblem(updater) is { } keyProblem)
        {
            problems.Add(new ReadinessProblem(
                ReadinessLevel.Error,
                $"updater enabled but {keyProblem}: it cannot read the content paks",
                "set Mistgate:Updater:PakAesKey (64 hex characters) or PakAesKeyFile, from your own client"));
        }
    }

    private static string? PakKeyProblem(UpdaterSettings updater)
    {
        string hex;
        if (updater.PakAesKeyFile.Length > 0)
        {
            if (!File.Exists(updater.PakAesKeyFile))
            {
                return $"the pak key file {updater.PakAesKeyFile} does not exist";
            }

            try
            {
                hex = File.ReadAllText(updater.PakAesKeyFile);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return $"the pak key file {updater.PakAesKeyFile} cannot be read ({exception.Message})";
            }
        }
        else
        {
            hex = updater.PakAesKey;
        }

        hex = hex.Trim();
        if (hex.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            hex = hex[2..];
        }

        if (hex.Length == 0)
        {
            return "no pak key is set";
        }

        return hex.Length == 64 && hex.All(Uri.IsHexDigit) ? null : "the pak key is not 64 hex characters";
    }

    private static void CheckAdmin(ReadinessContext context, List<ReadinessProblem> problems)
    {
        if (!context.Config.Admin.Enabled || context.HasAdminAccount != false)
        {
            return;
        }

        problems.Add(new ReadinessProblem(
            ReadinessLevel.Notice,
            "admin panel on but no admin account exists yet",
            $"open http://127.0.0.1:{context.Config.HttpPort}/admin and create the first owner with the setup token from the server log"));
    }

    private static bool HasFiles(string directory, string pattern)
    {
        try
        {
            return Directory.Exists(directory) && Directory.EnumerateFiles(directory, pattern).Any();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
