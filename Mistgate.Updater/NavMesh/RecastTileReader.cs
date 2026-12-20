using Mistgate.Updater.Infrastructure.Binary;
using Mistgate.Updater.NavMesh.Models;

namespace Mistgate.Updater.NavMesh;

/// <summary>
/// Reads one tile slot of a navmesh as UE 4.27 serializes it: tile ref and data size, ten array counts, the Recast tile header
/// ("DNAV", 29 values), the tile arrays, clusters and a compressed tile cache blob. Empty slots read as null.
/// </summary>
public static class RecastTileReader
{
    public const uint TileMagic = 0x444E4156;

    private const int PolyRecordLength = 32;
    private const int PolyLinkLength = 4;
    private const int DetailMeshLength = 10;
    private const int BvNodeLength = 16;
    private const int ClusterLength = 12;

    public static RecastTile? Read(BinaryReader reader)
    {
        var reference = reader.ReadUInt64();
        var size = reader.ReadInt32();
        if (reference == ulong.MaxValue || size == 0)
        {
            return null;
        }

        var counts = new int[10];
        for (var i = 0; i < counts.Length; i++)
        {
            counts[i] = reader.ReadInt32();
        }

        var header = TileHeader.Read(reader);
        header.RequireCounts(counts);

        var tile = ReadArrays(reader, header);

        if (header.OffMeshConCount != 0 || counts[8] != 0)
        {
            throw new NotSupportedException($"tile {header.X},{header.Y} has off-mesh connections");
        }

        SkipTrailer(reader, header);

        return tile;
    }

    private static RecastTile ReadArrays(BinaryReader reader, TileHeader header)
    {
        var verts = reader.ReadExact(header.VertCount * 12);
        var polys = ReadPolys(reader, header.PolyCount);
        var detailMeshes = reader.ReadExact(header.DetailMeshCount * DetailMeshLength);
        var detailVerts = reader.ReadExact(header.DetailVertCount * 12);
        var detailTris = reader.ReadExact(header.DetailTriCount * 4);
        var bvNodes = reader.ReadExact(header.BvNodeCount * BvNodeLength);

        return header.ToTile(verts, polys, detailMeshes, detailVerts, detailTris, bvNodes);
    }

    /// <summary>Polygons without their runtime link index (the first 4 bytes of each record).</summary>
    private static byte[] ReadPolys(BinaryReader reader, int count)
    {
        var length = PolyRecordLength - PolyLinkLength;
        var polys = new byte[checked(count * length)];

        for (var i = 0; i < count; i++)
        {
            reader.ReadExact(PolyRecordLength).AsSpan(PolyLinkLength).CopyTo(polys.AsSpan(i * length));
        }

        return polys;
    }

    private static void SkipTrailer(BinaryReader reader, TileHeader header)
    {
        reader.Skip(header.ClusterCount * ClusterLength);

        if (header.ClusterCount > 0)
        {
            reader.Skip(header.PolyCount * 2);
        }

        reader.Skip(reader.ReadInt32());
    }
}
