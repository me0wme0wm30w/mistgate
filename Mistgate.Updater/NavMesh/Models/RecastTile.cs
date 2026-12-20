namespace Mistgate.Updater.NavMesh.Models;

/// <summary>
/// One baked navmesh tile: its header values and the raw arrays (little-endian, Recast space) the M4NV file copies verbatim.
/// <see cref="Polys"/> holds 28 bytes per polygon (vertex and neighbour indices, flags, vertex count, area/type).
/// </summary>
public sealed record RecastTile
{
    public required int X { get; init; }
    public required int Y { get; init; }
    public required int Layer { get; init; }
    public required int PolyCount { get; init; }
    public required int VertCount { get; init; }
    public required int MaxLinkCount { get; init; }
    public required int DetailMeshCount { get; init; }
    public required int DetailVertCount { get; init; }
    public required int DetailTriCount { get; init; }
    public required int BvNodeCount { get; init; }

    public required float WalkableHeight { get; init; }
    public required float WalkableRadius { get; init; }
    public required float WalkableClimb { get; init; }
    public required float[] BoundsMin { get; init; }
    public required float[] BoundsMax { get; init; }
    public required float BvQuantFactor { get; init; }

    public required byte[] Verts { get; init; }
    public required byte[] Polys { get; init; }
    public required byte[] DetailMeshes { get; init; }
    public required byte[] DetailVerts { get; init; }
    public required byte[] DetailTris { get; init; }
    public required byte[] BvNodes { get; init; }
}
