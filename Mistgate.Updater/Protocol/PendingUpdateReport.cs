using System.Text;
using Mistgate.Updater.Infrastructure.Files;
using Mistgate.Updater.Installation;
using Mistgate.Updater.Installation.Models;
using Mistgate.Updater.Live.Models;
using Mistgate.Updater.Protocol.Models;

namespace Mistgate.Updater.Protocol;

/// <summary>
/// The note left for the operator when a new client is live but the server keeps the installed version:
/// GameData/.update/pending-&lt;version&gt;.md, saying why and what moves the server forward.
/// </summary>
public static class PendingUpdateReport
{
    /// <summary>Writes (or refreshes) the report and returns its path.</summary>
    public static string Write(InstallationLayout layout, InstalledData installed, LiveRelease live, ProtocolVerdict verdict)
    {
        var path = Path.Combine(layout.WorkDir, $"pending-{live.Version}.md");

        AtomicFile.WriteAllText(path, Render(installed, live, verdict));

        return path;
    }

    private static string Render(InstalledData installed, LiveRelease live, ProtocolVerdict verdict)
    {
        var text = new StringBuilder();

        text.AppendLine($"# Client {live.Version} is live; this server stays on {installed.ClientVersion}");
        text.AppendLine();
        text.AppendLine($"Checked {DateTimeOffset.UtcNow:yyyy-MM-dd HH:mm} UTC.");
        text.AppendLine($"Live data revision {live.DataInfo.Revision}, patch path `{live.Location.SubPath}`.");
        text.AppendLine();
        text.AppendLine($"Why: {verdict.Detail}.");
        text.AppendLine();

        if (verdict.Differences.Count > 0)
        {
            text.AppendLine("## Protocol differences");
            text.AppendLine();
            foreach (var difference in verdict.Differences)
            {
                text.AppendLine($"- {difference}");
            }

            text.AppendLine();
        }

        text.AppendLine($"## Moving the server to {live.Version}");
        text.AppendLine();
        text.AppendLine($"1. Update a client to {live.Version} and point `Mistgate:Updater:ClientExePath` at it.");
        text.AppendLine("2. If the protocol differs: run `tools/update` (`update_client.py all`, then `apply`),");
        text.AppendLine("   rebuild the server and run its tests.");
        text.AppendLine("3. Restart. With an unchanged protocol the updater then installs the new data by itself.");

        return text.ToString();
    }
}
