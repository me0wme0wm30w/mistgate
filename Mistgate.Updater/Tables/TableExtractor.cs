using System.Security.Cryptography;
using Mistgate.Updater.Exceptions;
using Mistgate.Updater.Paks;
using Mistgate.Updater.Patches.Models;

namespace Mistgate.Updater.Tables;

/// <summary>
/// Writes every file of a table pak flat into a folder (the layout GameData/tables uses) plus a REVISION file, and checks each csv
/// the table manifest lists against its md5. Any missing or different csv fails the whole extraction.
/// </summary>
public static class TableExtractor
{
    public const string RevisionFileName = "REVISION";

    /// <summary>Extracts into <paramref name="targetDir"/> and returns file name -> md5 of what was written.</summary>
    public static async Task<IReadOnlyDictionary<string, string>> ExtractAsync(
        MountedPak pak,
        DataInfo info,
        string targetDir,
        CancellationToken ct)
    {
        Directory.CreateDirectory(targetDir);

        var byName = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var byPath = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var file in pak.Files)
        {
            var data = pak.Read(file);
            var md5 = Convert.ToHexStringLower(MD5.HashData(data));
            var name = Path.GetFileName(file.Path);

            await File.WriteAllBytesAsync(Path.Combine(targetDir, name), data, ct);

            byName[name] = md5;
            byPath[PathInRevision(file.Path, info.Revision)] = md5;
        }

        Verify(info, byPath, pak.Name);

        await File.WriteAllTextAsync(Path.Combine(targetDir, RevisionFileName), info.Revision + "\n", ct);

        return byName;
    }

    /// <summary>The pak stores tables under a revision folder; the table manifest names them relative to it.</summary>
    private static string PathInRevision(string path, string revision)
    {
        var marker = $"/{revision}/";
        var at = path.IndexOf(marker, StringComparison.Ordinal);

        return at < 0 ? path.TrimStart('/') : path[(at + marker.Length)..].TrimStart('/');
    }

    private static void Verify(DataInfo info, IReadOnlyDictionary<string, string> extracted, string pakName)
    {
        var missing = new List<string>();
        var different = new List<string>();

        foreach (var (path, md5) in info.FilesByPath())
        {
            if (!extracted.TryGetValue(path, out var actual))
            {
                missing.Add(path);
            }
            else if (actual != md5)
            {
                different.Add(path);
            }
        }

        if (missing.Count > 0 || different.Count > 0)
        {
            throw new UpdateFailedException(
                $"{pakName} does not match datainfo.json revision {info.Revision}: {missing.Count} missing, {different.Count} different " +
                $"({string.Join(", ", missing.Concat(different).Take(5))})");
        }
    }
}
