using Mistgate.Updater.Tables;

namespace Mistgate.Updater.NavMesh;

/// <summary>
/// Which maps each navmesh file is cut from: the NAVIMESH table names the file per NaviMeshId, the STAGE table points stages at ids
/// (NaviMeshId_Main, NaviMeshId_Sub01) and gives their map (GraphicLevel). Maps keep table order; the first that holds a navmesh wins.
/// </summary>
public static class NavMeshSources
{
    private static readonly string[] StageColumns = ["NaviMeshId_Main", "NaviMeshId_Sub01"];

    /// <summary>Navmesh file name -> map paths, normalized and without extension ("/game/maps/.../fd_x").</summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> Load(string tablesDir)
    {
        var fileById = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var row in CsvRecords.Read(Path.Combine(tablesDir, "NAVIMESH.csv")))
        {
            fileById[row.GetValueOrDefault("NaviMeshId", "")] = row.GetValueOrDefault("Navimesh", "");
        }

        var maps = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var file in fileById.Values.Where(f => f.Length > 0))
        {
            maps.TryAdd(file, []);
        }

        foreach (var row in CsvRecords.Read(Path.Combine(tablesDir, "STAGE.csv")))
        {
            AddStage(row, fileById, maps);
        }

        return maps.ToDictionary(m => m.Key, m => (IReadOnlyList<string>)m.Value, StringComparer.Ordinal);
    }

    private static void AddStage(
        IReadOnlyDictionary<string, string> stage,
        Dictionary<string, string> fileById,
        Dictionary<string, List<string>> maps)
    {
        var level = stage.GetValueOrDefault("GraphicLevel", "");
        if (!level.StartsWith("/Game/", StringComparison.Ordinal))
        {
            return;
        }

        var map = level.Split('.')[0].ToLowerInvariant();

        foreach (var column in StageColumns)
        {
            if (!fileById.TryGetValue(stage.GetValueOrDefault(column, ""), out var file) || file.Length == 0)
            {
                continue;
            }

            if (!maps[file].Contains(map))
            {
                maps[file].Add(map);
            }
        }
    }
}
