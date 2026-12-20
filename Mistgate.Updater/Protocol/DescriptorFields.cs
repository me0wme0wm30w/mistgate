using Google.Protobuf;

namespace Mistgate.Updater.Protocol;

/// <summary>
/// Measures a serialized FileDescriptorProto inside a larger buffer: its top-level fields are read while their numbers and wire types
/// are ones that message defines; the first field that does not fit (or a second file name) ends it.
/// </summary>
public static class DescriptorFields
{
    private const int FileNameField = 1;

    private static readonly Dictionary<int, WireFormat.WireType> WireTypes = new()
    {
        [1] = WireFormat.WireType.LengthDelimited,
        [2] = WireFormat.WireType.LengthDelimited,
        [3] = WireFormat.WireType.LengthDelimited,
        [4] = WireFormat.WireType.LengthDelimited,
        [5] = WireFormat.WireType.LengthDelimited,
        [6] = WireFormat.WireType.LengthDelimited,
        [7] = WireFormat.WireType.LengthDelimited,
        [8] = WireFormat.WireType.LengthDelimited,
        [9] = WireFormat.WireType.LengthDelimited,
        [10] = WireFormat.WireType.Varint,
        [11] = WireFormat.WireType.Varint,
        [12] = WireFormat.WireType.LengthDelimited,
        [14] = WireFormat.WireType.Varint,
        [15] = WireFormat.WireType.LengthDelimited,
    };

    /// <summary>Length in bytes of the descriptor starting at <paramref name="start"/>.</summary>
    public static int Length(byte[] data, int start)
    {
        var input = new CodedInputStream(data, start, data.Length - start);
        var end = start;
        var seenField = false;

        try
        {
            uint tag;
            while ((tag = input.ReadTag()) != 0 && Fits(tag, seenField))
            {
                input.SkipLastField();

                seenField = true;
                end = (int)input.Position;
            }
        }
        catch (InvalidProtocolBufferException)
        {
            // malformed or truncated field: the descriptor ends before it
        }

        return end - start;
    }

    private static bool Fits(uint tag, bool seenField)
    {
        var field = WireFormat.GetTagFieldNumber(tag);

        if (field == FileNameField && seenField)
        {
            return false;
        }

        return WireTypes.TryGetValue(field, out var expected) && expected == WireFormat.GetTagWireType(tag);
    }
}
