using System.Text;
using Mistgate.Updater.NavMesh.Models;

namespace Mistgate.Updater.NavMesh;

/// <summary>
/// Writes the server's navmesh container (GameData/navmesh/NAVIMESH_*.bin, read by the game's navmesh loader): "M4NV", version 1,
/// 6 vertices per polygon, the source map path, then per mesh its grid and walkable values and per tile its header and arrays.
/// Little-endian throughout, Recast space as baked.
/// </summary>
public static class M4nvWriter
{
    private const int Version = 1;
    private const int VertsPerPoly = 6;

    private static ReadOnlySpan<byte> Magic => "M4NV"u8;

    public static byte[] Write(IReadOnlyList<RecastNavMesh> meshes, string source)
    {
        using var buffer = new MemoryStream();
        using var writer = new BinaryWriter(buffer, Encoding.UTF8, leaveOpen: true);

        var sourceBytes = Encoding.UTF8.GetBytes(source);
        writer.Write(Magic);
        writer.Write(Version);
        writer.Write(VertsPerPoly);
        writer.Write(sourceBytes.Length);
        writer.Write(sourceBytes);
        writer.Write(meshes.Count);

        foreach (var mesh in meshes)
        {
            WriteMesh(writer, mesh);
        }

        writer.Flush();
        return buffer.ToArray();
    }

    private static void WriteMesh(BinaryWriter writer, RecastNavMesh mesh)
    {
        var first = mesh.Tiles[0];

        WriteFloats(writer, mesh.Origin);
        writer.Write(mesh.TileWidth);
        writer.Write(mesh.TileHeight);
        writer.Write(first.WalkableHeight);
        writer.Write(first.WalkableRadius);
        writer.Write(first.WalkableClimb);
        writer.Write(mesh.Tiles.Count);

        foreach (var tile in mesh.Tiles)
        {
            WriteTile(writer, tile);
        }
    }

    private static void WriteTile(BinaryWriter writer, RecastTile tile)
    {
        int[] header =
        [
            tile.X, tile.Y, tile.Layer, tile.PolyCount, tile.VertCount, tile.MaxLinkCount,
            tile.DetailMeshCount, tile.DetailVertCount, tile.DetailTriCount, tile.BvNodeCount,
        ];

        foreach (var value in header)
        {
            writer.Write(value);
        }

        WriteFloats(writer, tile.BoundsMin);
        WriteFloats(writer, tile.BoundsMax);
        writer.Write(tile.BvQuantFactor);

        writer.Write(tile.Verts);
        writer.Write(tile.Polys);
        writer.Write(tile.DetailMeshes);
        writer.Write(tile.DetailVerts);
        writer.Write(tile.DetailTris);
        writer.Write(tile.BvNodes);
    }

    private static void WriteFloats(BinaryWriter writer, float[] values)
    {
        foreach (var value in values)
        {
            writer.Write(value);
        }
    }
}
