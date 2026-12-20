namespace Mistgate.Updater.Patches.Models;

/// <summary>The table manifest: the data revision and the md5 of every csv in its table pak, grouped by folder.</summary>
public sealed record DataInfo(string Revision, IReadOnlyList<DataInfoGroup> List)
{
    /// <summary>Path inside the revision folder -> lower-case md5.</summary>
    public IReadOnlyDictionary<string, string> FilesByPath()
    {
        var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var group in List)
        {
            foreach (var (name, md5) in group.Files)
            {
                var path = group.Name.Length == 0 ? name : $"{group.Name}/{name}";
                files[path] = md5.ToLowerInvariant();
            }
        }

        return files;
    }

    /// <summary>File name -> lower-case md5, the way the tables are installed (every folder flattened into GameData/tables).</summary>
    public IReadOnlyDictionary<string, string> FilesByName()
    {
        var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (path, md5) in FilesByPath())
        {
            files[Path.GetFileName(path)] = md5;
        }

        return files;
    }
}
