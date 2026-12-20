namespace Mistgate.Updater.Infrastructure.Binary;

/// <summary>
/// What <see cref="BinaryReader"/> lacks for baked UE data: exact-length reads and skips that fail at the end of the data
/// (instead of returning less or seeking past it).
/// </summary>
public static class BinaryReaderExtensions
{
    /// <summary>A little-endian reader over <paramref name="data"/>, starting at <paramref name="position"/>.</summary>
    public static BinaryReader Over(byte[] data, int position = 0)
    {
        var stream = new MemoryStream(data, writable: false)
        {
            Position = position,
        };

        return new BinaryReader(stream);
    }

    public static byte[] ReadExact(this BinaryReader reader, int count)
    {
        RequireAvailable(reader, count);

        return reader.ReadBytes(count);
    }

    public static void Skip(this BinaryReader reader, int count)
    {
        RequireAvailable(reader, count);

        reader.BaseStream.Seek(count, SeekOrigin.Current);
    }

    private static void RequireAvailable(BinaryReader reader, int count)
    {
        var stream = reader.BaseStream;

        if (count < 0 || count > stream.Length - stream.Position)
        {
            throw new EndOfStreamException($"{count} bytes wanted at {stream.Position}, {stream.Length - stream.Position} left");
        }
    }
}
