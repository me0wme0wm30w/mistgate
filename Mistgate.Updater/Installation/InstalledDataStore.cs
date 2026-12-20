using System.Security.Cryptography;
using System.Text.Json;
using Mistgate.Config;
using Mistgate.Updater.Exceptions;
using Mistgate.Updater.Infrastructure.Files;
using Mistgate.Updater.Infrastructure.Json;
using Mistgate.Updater.Installation.Models;
using Mistgate.Updater.Tables;

namespace Mistgate.Updater.Installation;

/// <summary>Reads and writes update-state.json, and describes an installation that has none yet from the config and the files on disk.</summary>
public sealed class InstalledDataStore(InstallationLayout layout)
{
    public InstalledData? Load()
    {
        if (!File.Exists(layout.StateFile))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize(File.ReadAllText(layout.StateFile), UpdaterJson.Default.InstalledData)
                ?? throw new UpdateFailedException($"{layout.StateFile} is empty");
        }
        catch (JsonException e)
        {
            throw new UpdateFailedException($"{layout.StateFile} is not a valid state file ({e.Message})", e);
        }
    }

    public static void Save(InstalledData data, string path)
    {
        AtomicFile.WriteAllText(path, JsonSerializer.Serialize(data, UpdaterJson.Indented.InstalledData));
    }

    /// <summary>
    /// The installation as the server runs it without a state file: the first configured client version and patch path, the data
    /// revision in tables/REVISION and the md5 of every table on disk. The navmesh manifest is filled in by the caller.
    /// </summary>
    public InstalledData Bootstrap(ServerConfig cfg)
    {
        var version = cfg.ClientVersions.FirstOrDefault()
            ?? throw new UpdateFailedException("Mistgate:ClientVersions is empty: the installed client version is unknown");

        var revisionFile = Path.Combine(layout.Tables, TableExtractor.RevisionFileName);
        var revision = File.Exists(revisionFile) ? File.ReadAllText(revisionFile).Trim() : "";

        return new InstalledData(version, revision, cfg.PatchRootUrl, cfg.PatchSubPath, HashTables(), [], DateTimeOffset.UtcNow);
    }

    private Dictionary<string, string> HashTables()
    {
        var hashes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!Directory.Exists(layout.Tables))
        {
            return hashes;
        }

        foreach (var file in Directory.EnumerateFiles(layout.Tables))
        {
            var name = Path.GetFileName(file);
            if (name == TableExtractor.RevisionFileName)
            {
                continue;
            }

            using var stream = File.OpenRead(file);
            hashes[name] = Convert.ToHexStringLower(MD5.HashData(stream));
        }

        return hashes;
    }
}
