namespace Mistgate.Updater.NavMesh.Models;

/// <summary>One serialized navmesh found in a map: its grid origin and tile size, the non-empty tiles, and where it ends in the map file.</summary>
public sealed record RecastNavMesh(float[] Origin, float TileWidth, float TileHeight, IReadOnlyList<RecastTile> Tiles, int End)
{
    public int PolyTotal => Tiles.Sum(tile => tile.PolyCount);
}
