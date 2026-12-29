using System.Text;
using System.Text.RegularExpressions;

namespace Mistgate.Server.Setup;

/// <summary>
/// Points an installed client at this server: rewrites the ServerInfoURL setting of its build settings file (the bootstrap
/// document URL the client reads first). Before the first change a copy of the file is kept next to it
/// (<see cref="BackupSuffix"/>); an existing copy is never overwritten, so it keeps the original value. Line endings,
/// quoting and the rest of the file stay as they are.
/// </summary>
public static partial class ClientServerInfoPointer
{
    public const string BackupSuffix = ".before-mistgate";

    /// <summary>The bootstrap document URL of this server for the PC client.</summary>
    public static string ServerInfoUrl(string host, int httpPort) => $"http://{host}:{httpPort}/env/WIN/env.json";

    /// <summary>
    /// Sets ServerInfoURL in <paramref name="settingsPath"/> to <paramref name="url"/>. Returns the previous value, or null
    /// when the file has no ServerInfoURL line (then nothing is written).
    /// </summary>
    public static string? Point(string settingsPath, string url)
    {
        var bytes = File.ReadAllBytes(settingsPath);
        var hasBom = bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble);
        var text = new UTF8Encoding(false).GetString(hasBom ? bytes[Encoding.UTF8.Preamble.Length..] : bytes);

        var match = ServerInfoLine().Match(text);
        if (!match.Success)
        {
            return null;
        }

        var previous = match.Groups["value"].Value;
        var quote = match.Groups["open"].Value;
        var rewritten = text[..match.Groups["open"].Index]
            + quote + url + quote
            + text[(match.Groups["close"].Index + match.Groups["close"].Length)..];

        var backup = settingsPath + BackupSuffix;
        if (!File.Exists(backup))
        {
            File.Copy(settingsPath, backup);
        }

        var body = new UTF8Encoding(false).GetBytes(rewritten);
        File.WriteAllBytes(settingsPath, hasBom ? [.. Encoding.UTF8.Preamble, .. body] : body);

        return previous;
    }

    /// <summary>One <c>ServerInfoURL=value</c> line (value optionally in double quotes), up to but excluding its line end.</summary>
    [GeneratedRegex("""^[ \t]*ServerInfoURL[ \t]*=[ \t]*(?<open>"?)(?<value>[^"\r\n]*)(?<close>"?)[ \t]*(?=\r?$)""",
        RegexOptions.Multiline | RegexOptions.IgnoreCase)]
    private static partial Regex ServerInfoLine();
}
