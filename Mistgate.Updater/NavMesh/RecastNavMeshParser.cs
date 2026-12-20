using System.Buffers.Binary;
using Mistgate.Updater.Infrastructure.Binary;
using Mistgate.Updater.NavMesh.Models;

namespace Mistgate.Updater.NavMesh;

/// <summary>
/// Finds the navmeshes baked into a cooked map file (a map can hold several). Each is located from its first tile's "DNAV" magic:
/// the navmesh header (tile count, origin, tile size, limits) sits 84 bytes before it, plus 12 bytes per leading empty tile slot.
/// </summary>
public static class RecastNavMeshParser
{
    private const int FirstTileOffset = 84;
    private const int EmptySlotLength = 12;
    private const int MaxLeadingEmptySlots = 256;
    private const int MaxTiles = 1_000_000;

    private static ReadOnlySpan<byte> MagicBytes => "VAND"u8;

    public static IReadOnlyList<RecastNavMesh> FindAll(byte[] map)
    {
        var meshes = new List<RecastNavMesh>();
        var position = 0;

        while (true)
        {
            var hit = map.AsSpan(position).IndexOf(MagicBytes);
            if (hit < 0)
            {
                break;
            }

            var magicAt = position + hit;
            var mesh = TryParseBefore(map, magicAt);

            if (mesh is null)
            {
                position = magicAt + MagicBytes.Length;
            }
            else
            {
                meshes.Add(mesh);
                position = mesh.End;
            }
        }

        return meshes;
    }

    private static RecastNavMesh? TryParseBefore(byte[] map, int magicAt)
    {
        for (var back = FirstTileOffset; back < FirstTileOffset + EmptySlotLength * MaxLeadingEmptySlots; back += EmptySlotLength)
        {
            var start = magicAt - back;
            if (start < 0)
            {
                return null;
            }

            if (!LooksLikeHeader(map, start))
            {
                continue;
            }

            try
            {
                return Parse(map, start);
            }
            catch (Exception e) when (e is InvalidDataException or EndOfStreamException or NotSupportedException or OverflowException)
            {
                // not a navmesh after all (or an unsupported one): try the next candidate offset
            }
        }

        return null;
    }

    /// <summary>A plausible tile count and square, positive tiles.</summary>
    private static bool LooksLikeHeader(byte[] map, int start)
    {
        if (start + 24 > map.Length)
        {
            return false;
        }

        var header = map.AsSpan(start);
        var tileCount = BinaryPrimitives.ReadInt32LittleEndian(header);
        var tileWidth = BinaryPrimitives.ReadSingleLittleEndian(header[16..]);
        var tileHeight = BinaryPrimitives.ReadSingleLittleEndian(header[20..]);

        return tileCount is > 0 and < MaxTiles && tileWidth > 0 && tileWidth == tileHeight;
    }

    private static RecastNavMesh Parse(byte[] map, int start)
    {
        using var reader = BinaryReaderExtensions.Over(map, start);

        var tileCount = reader.ReadInt32();
        float[] origin = [reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()];
        var tileWidth = reader.ReadSingle();
        var tileHeight = reader.ReadSingle();

        // maximum tile and polygon counts: not needed
        reader.Skip(8);

        var tiles = new List<RecastTile>();
        for (var i = 0; i < tileCount; i++)
        {
            if (RecastTileReader.Read(reader) is { } tile)
            {
                tiles.Add(tile);
            }
        }

        return new RecastNavMesh(origin, tileWidth, tileHeight, tiles, (int)reader.BaseStream.Position);
    }
}
