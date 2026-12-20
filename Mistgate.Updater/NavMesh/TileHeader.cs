using Mistgate.Updater.Infrastructure.Binary;
using Mistgate.Updater.NavMesh.Models;

namespace Mistgate.Updater.NavMesh;

/// <summary>The Recast tile header (29 little-endian values) as read, checked against the slot's own array counts.</summary>
public sealed class TileHeader
{
    public int X { get; private init; }
    public int Y { get; private init; }
    public int Layer { get; private init; }
    public int PolyCount { get; private init; }
    public int VertCount { get; private init; }
    public int MaxLinkCount { get; private init; }
    public int DetailMeshCount { get; private init; }
    public int DetailVertCount { get; private init; }
    public int DetailTriCount { get; private init; }
    public int BvNodeCount { get; private init; }
    public int OffMeshConCount { get; private init; }
    public int ClusterCount { get; private init; }

    public float[] Walkable { get; private init; } = [];
    public float[] BoundsMin { get; private init; } = [];
    public float[] BoundsMax { get; private init; } = [];
    public float BvQuantFactor { get; private init; }

    public static TileHeader Read(BinaryReader reader)
    {
        var ints = new int[15];
        for (var i = 0; i < ints.Length; i++)
        {
            ints[i] = reader.ReadInt32();
        }

        if ((uint)ints[0] != RecastTileReader.TileMagic)
        {
            throw new InvalidDataException($"no tile header at {reader.BaseStream.Position - 60}");
        }

        var floats = new float[10];
        for (var i = 0; i < floats.Length; i++)
        {
            floats[i] = reader.ReadSingle();
        }

        var clusterCount = reader.ReadInt32();
        reader.Skip(3 * 4);

        return new TileHeader
        {
            X = ints[2],
            Y = ints[3],
            Layer = ints[4],
            PolyCount = ints[6],
            VertCount = ints[7],
            MaxLinkCount = ints[8],
            DetailMeshCount = ints[9],
            DetailVertCount = ints[10],
            DetailTriCount = ints[11],
            BvNodeCount = ints[12],
            OffMeshConCount = ints[13],
            ClusterCount = clusterCount,
            Walkable = floats[0..3],
            BoundsMin = floats[3..6],
            BoundsMax = floats[6..9],
            BvQuantFactor = floats[9],
        };
    }

    /// <summary>The slot's counts (vert, poly, -, detail mesh, detail vert, detail tri, bv node, off-mesh, ...) must match the header.</summary>
    public void RequireCounts(int[] counts)
    {
        int[] expected = [VertCount, PolyCount, DetailMeshCount, DetailVertCount, DetailTriCount, BvNodeCount, OffMeshConCount];
        int[] actual = [counts[0], counts[1], counts[3], counts[4], counts[5], counts[6], counts[7]];

        if (!expected.SequenceEqual(actual))
        {
            throw new InvalidDataException($"tile {X},{Y}: array counts do not match the header");
        }
    }

    public RecastTile ToTile(byte[] verts, byte[] polys, byte[] detailMeshes, byte[] detailVerts, byte[] detailTris, byte[] bvNodes)
    {
        return new RecastTile
        {
            X = X,
            Y = Y,
            Layer = Layer,
            PolyCount = PolyCount,
            VertCount = VertCount,
            MaxLinkCount = MaxLinkCount,
            DetailMeshCount = DetailMeshCount,
            DetailVertCount = DetailVertCount,
            DetailTriCount = DetailTriCount,
            BvNodeCount = BvNodeCount,
            WalkableHeight = Walkable[0],
            WalkableRadius = Walkable[1],
            WalkableClimb = Walkable[2],
            BoundsMin = BoundsMin,
            BoundsMax = BoundsMax,
            BvQuantFactor = BvQuantFactor,
            Verts = verts,
            Polys = polys,
            DetailMeshes = detailMeshes,
            DetailVerts = detailVerts,
            DetailTris = detailTris,
            BvNodes = bvNodes,
        };
    }
}
