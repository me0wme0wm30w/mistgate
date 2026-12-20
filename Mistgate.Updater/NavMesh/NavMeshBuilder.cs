using Mistgate.Updater.Exceptions;
using Mistgate.Updater.NavMesh.Models;
using Mistgate.Updater.Paks;
using Mistgate.Updater.Paks.Models;

namespace Mistgate.Updater.NavMesh;

/// <summary>
/// Builds one navmesh file: the first of its cooked maps that holds navmesh tiles, largest mesh first.
/// </summary>
public static class NavMeshBuilder
{
    private static readonly string[] Extensions = [".uexp", ".umap"];

    /// <summary>Map files a navmesh file can be built from (normalized pak paths).</summary>
    public static IEnumerable<string> MapFiles(IEnumerable<string> maps)
    {
        return maps.SelectMany(map => Extensions.Select(extension => map + extension));
    }

    /// <summary>The M4NV bytes, or null when no map of the list is in the paks or holds a navmesh.</summary>
    public static async Task<byte[]?> BuildAsync(IReadOnlyList<string> maps, ContentPaks paks, CancellationToken ct)
    {
        foreach (var key in MapFiles(maps))
        {
            if (await paks.FindAsync(key) is not { } hit)
            {
                continue;
            }

            var meshes = await ReadMeshesAsync(hit, ct);
            if (meshes.Count > 0)
            {
                return M4nvWriter.Write(meshes.OrderByDescending(m => m.PolyTotal).ToList(), key);
            }
        }

        return null;
    }

    private static async Task<IReadOnlyList<RecastNavMesh>> ReadMeshesAsync(MountedFile file, CancellationToken ct)
    {
        try
        {
            var map = await Task.Run(file.Read, ct);

            return RecastNavMeshParser.FindAll(map).Where(m => m.Tiles.Count > 0).ToList();
        }
        catch (Exception e) when (e is not (OperationCanceledException or UpdateFailedException))
        {
            // an unreadable or unparsable map file counts as holding no navmesh, like a missing one
            return [];
        }
    }
}
