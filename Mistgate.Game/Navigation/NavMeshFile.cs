using System.Diagnostics;
using System.Text;
using DotRecast.Core.Numerics;
using DotRecast.Detour;

namespace Mistgate.Game.Navigation;

/// <summary>
/// Reads our M4NV container (GameData/navmesh/NAVIMESH_*.bin: the Recast navmesh tiles of a stage) into a Detour
/// <see cref="DtNavMesh"/>.
/// Only the first (largest) mesh of a file is used; data stays in Recast space (see <see cref="NavAxis"/>).
/// </summary>
public static class NavMeshFile
{
    private const int Version = 1;
    private const string Magic = "M4NV";
    private const int ReadBufferSize = 1 << 16;
    private const int TriangleStride = 4;

    public static DtNavMesh Load(string path, out NavMeshInfo info)
    {
        var stopwatch = Stopwatch.StartNew();
        using var reader = new BinaryReader(new BufferedStream(File.OpenRead(path), ReadBufferSize));

        var (vertsPerPoly, source) = ReadHeader(reader, path);

        var origin = Vec(reader);
        var tileWidth = reader.ReadSingle();
        var tileHeight = reader.ReadSingle();
        var agentHeight = reader.ReadSingle();
        var agentRadius = reader.ReadSingle();
        var agentClimb = reader.ReadSingle();
        var tileCount = reader.ReadInt32();

        var tiles = new List<DtMeshData>(tileCount);
        for (var tile = 0; tile < tileCount; tile++)
        {
            tiles.Add(ReadTile(reader, vertsPerPoly, agentHeight, agentRadius, agentClimb));
        }

        var navMesh = new DtNavMesh();
        var parameters = new DtNavMeshParams
        {
            orig = origin,
            tileWidth = tileWidth,
            tileHeight = tileHeight,
            maxTiles = Math.Max(1, tileCount),
            maxPolys = Math.Max(1, tiles.Count == 0 ? 1 : tiles.Max(tile => tile.header.polyCount)),
        };
        navMesh.Init(parameters, vertsPerPoly);
        AddTiles(navMesh, tiles, path);

        var polyCount = tiles.Sum(tile => tile.header.polyCount);
        var (min, max) = Bounds(tiles);

        // UE: X = -rx, Y = -rz, Z = ry
        info = new NavMeshInfo(
            Path.GetFileName(path),
            source,
            tileCount,
            polyCount,
            tileWidth,
            agentHeight,
            agentRadius,
            agentClimb,
            -max.X,
            -min.X,
            -max.Z,
            -min.Z,
            min.Y,
            max.Y,
            stopwatch.Elapsed.TotalMilliseconds);

        return navMesh;
    }

    /// <summary>Magic, version, vertices per polygon, source name and mesh count. Returns what the loader needs.</summary>
    private static (int VertsPerPoly, string Source) ReadHeader(BinaryReader reader, string path)
    {
        if (Encoding.ASCII.GetString(reader.ReadBytes(4)) != Magic)
        {
            throw new InvalidDataException($"{path}: not an M4NV navmesh");
        }

        var version = reader.ReadInt32();
        if (version != Version)
        {
            throw new InvalidDataException($"{path}: M4NV version {version} not supported");
        }

        var vertsPerPoly = reader.ReadInt32();
        var source = Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadInt32()));

        var meshCount = reader.ReadInt32();
        if (meshCount < 1)
        {
            throw new InvalidDataException($"{path}: no meshes");
        }

        return (vertsPerPoly, source);
    }

    private static void AddTiles(DtNavMesh navMesh, List<DtMeshData> tiles, string path)
    {
        foreach (var tile in tiles)
        {
            var status = navMesh.AddTile(tile, 0, 0, out _);
            if (status.Failed())
            {
                var header = tile.header;
                throw new InvalidDataException(
                    $"{path}: AddTile({header.x},{header.y},{header.layer}) failed: {status}");
            }
        }
    }

    /// <summary>Recast-space bounding box of all tiles.</summary>
    private static (RcVec3f Min, RcVec3f Max) Bounds(List<DtMeshData> tiles)
    {
        var min = new RcVec3f(float.MaxValue, float.MaxValue, float.MaxValue);
        var max = new RcVec3f(float.MinValue, float.MinValue, float.MinValue);

        foreach (var tile in tiles)
        {
            min = new RcVec3f(
                Math.Min(min.X, tile.header.bmin.X),
                Math.Min(min.Y, tile.header.bmin.Y),
                Math.Min(min.Z, tile.header.bmin.Z));
            max = new RcVec3f(
                Math.Max(max.X, tile.header.bmax.X),
                Math.Max(max.Y, tile.header.bmax.Y),
                Math.Max(max.Z, tile.header.bmax.Z));
        }

        return (min, max);
    }

    private static DtMeshData ReadTile(
        BinaryReader reader,
        int vertsPerPoly,
        float agentHeight,
        float agentRadius,
        float agentClimb)
    {
        var header = ReadTileHeader(reader, agentHeight, agentRadius, agentClimb);

        var verts = Floats(reader, header.vertCount * 3);
        var (polys, edges, portals) = ReadPolys(reader, header.polyCount, vertsPerPoly);

        // Detour sizes the link pool as edges + 2*portals (+ off-mesh); never trust a smaller baked value.
        header.maxLinkCount = Math.Max(1, Math.Max(header.maxLinkCount, edges + portals * 2));

        var detailMeshes = new DtPolyDetail[header.detailMeshCount];
        for (var i = 0; i < header.detailMeshCount; i++)
        {
            detailMeshes[i] = new DtPolyDetail(reader.ReadInt32(), reader.ReadInt32(), reader.ReadByte(), reader.ReadByte());
        }

        var detailVerts = Floats(reader, header.detailVertCount * 3);
        var detailTris = new int[header.detailTriCount * TriangleStride];
        for (var i = 0; i < detailTris.Length; i++)
        {
            detailTris[i] = reader.ReadByte();
        }

        var bvTree = ReadBvTree(reader, header.bvNodeCount);

        return new DtMeshData
        {
            header = header,
            verts = verts,
            polys = polys,
            detailMeshes = detailMeshes,
            detailVerts = detailVerts,
            detailTris = detailTris,
            bvTree = bvTree,
            offMeshCons = [],
        };
    }

    private static DtMeshHeader ReadTileHeader(BinaryReader reader, float agentHeight, float agentRadius, float agentClimb)
    {
        var header = new DtMeshHeader
        {
            magic = DtDetour.DT_NAVMESH_MAGIC,
            version = DtDetour.DT_NAVMESH_VERSION,
            x = reader.ReadInt32(),
            y = reader.ReadInt32(),
            layer = reader.ReadInt32(),
            polyCount = reader.ReadInt32(),
            vertCount = reader.ReadInt32(),
            maxLinkCount = reader.ReadInt32(),
            detailMeshCount = reader.ReadInt32(),
            detailVertCount = reader.ReadInt32(),
            detailTriCount = reader.ReadInt32(),
            bvNodeCount = reader.ReadInt32(),
            walkableHeight = agentHeight,
            walkableRadius = agentRadius,
            walkableClimb = agentClimb,
        };
        header.bmin = Vec(reader);
        header.bmax = Vec(reader);
        header.bvQuantFactor = reader.ReadSingle();
        header.offMeshConCount = 0;
        header.offMeshBase = header.polyCount;

        return header;
    }

    /// <summary>The tile's polygons, plus its edge and portal (external link) counts for sizing the link pool.</summary>
    private static (DtPoly[] Polys, int Edges, int Portals) ReadPolys(BinaryReader reader, int count, int vertsPerPoly)
    {
        var polys = new DtPoly[count];
        var edges = 0;
        var portals = 0;

        for (var i = 0; i < count; i++)
        {
            var poly = new DtPoly(i, vertsPerPoly);
            for (var k = 0; k < vertsPerPoly; k++)
            {
                poly.verts[k] = reader.ReadUInt16();
            }

            for (var k = 0; k < vertsPerPoly; k++)
            {
                poly.neis[k] = reader.ReadUInt16();
            }

            poly.flags = reader.ReadUInt16();
            poly.vertCount = reader.ReadByte();
            poly.areaAndtype = reader.ReadByte();

            for (var k = 0; k < poly.vertCount; k++)
            {
                edges++;

                if ((poly.neis[k] & DtDetour.DT_EXT_LINK) != 0)
                {
                    portals++;
                }
            }

            polys[i] = poly;
        }

        return (polys, edges, portals);
    }

    private static DtBVNode[] ReadBvTree(BinaryReader reader, int count)
    {
        var nodes = new DtBVNode[count];

        for (var i = 0; i < count; i++)
        {
            nodes[i] = new DtBVNode
            {
                bmin = new RcVec3i(reader.ReadUInt16(), reader.ReadUInt16(), reader.ReadUInt16()),
                bmax = new RcVec3i(reader.ReadUInt16(), reader.ReadUInt16(), reader.ReadUInt16()),
                i = reader.ReadInt32(),
            };
        }

        return nodes;
    }

    private static RcVec3f Vec(BinaryReader reader) => new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());

    private static float[] Floats(BinaryReader reader, int count)
    {
        var values = new float[count];
        for (var i = 0; i < count; i++)
        {
            values[i] = reader.ReadSingle();
        }

        return values;
    }
}
