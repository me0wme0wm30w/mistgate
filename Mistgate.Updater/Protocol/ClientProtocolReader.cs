using Google.Protobuf;
using Google.Protobuf.Reflection;

namespace Mistgate.Updater.Protocol;

/// <summary>
/// Reads the protocol definitions shipped with the client: standard protobuf file descriptors stored in its executable,
/// each found by its ".proto" file name and parsed as a FileDescriptorProto.
/// </summary>
public static class ClientProtocolReader
{
    private const byte NameTag = 0x0A;
    private const int MinNameLength = 7;
    private const int MaxNameLength = 127;
    private const int MinDescriptorLength = 20;

    private static ReadOnlySpan<byte> ProtoSuffix => ".proto"u8;

    /// <summary>File name -> descriptor for every definition found; a name found twice keeps the last copy.</summary>
    public static IReadOnlyDictionary<string, FileDescriptorProto> Read(byte[] image)
    {
        var found = new Dictionary<string, FileDescriptorProto>(StringComparer.Ordinal);
        var position = 0;

        while (true)
        {
            var hit = image.AsSpan(position).IndexOf(ProtoSuffix);
            if (hit < 0)
            {
                break;
            }

            var nameEnd = position + hit + ProtoSuffix.Length;
            position = position + hit + 1;

            if (TryParseAt(image, nameEnd, out var descriptor))
            {
                found[descriptor.Name] = descriptor;
            }
        }

        return found;
    }

    private static bool TryParseAt(byte[] image, int nameEnd, out FileDescriptorProto descriptor)
    {
        descriptor = null!;

        if (FindStart(image, nameEnd) is not int start)
        {
            return false;
        }

        var length = DescriptorFields.Length(image, start);
        if (length < MinDescriptorLength)
        {
            return false;
        }

        try
        {
            descriptor = FileDescriptorProto.Parser.ParseFrom(image, start, length);
            return true;
        }
        catch (InvalidProtocolBufferException)
        {
            return false;
        }
    }

    /// <summary>Start of a descriptor whose first field is the file name ending at <paramref name="nameEnd"/>.</summary>
    private static int? FindStart(ReadOnlySpan<byte> image, int nameEnd)
    {
        for (var length = MinNameLength; length <= MaxNameLength; length++)
        {
            var nameStart = nameEnd - length;
            if (nameStart < 2)
            {
                return null;
            }

            if (image[nameStart - 1] == length && image[nameStart - 2] == NameTag && IsFileName(image[nameStart..nameEnd]))
            {
                return nameStart - 2;
            }
        }

        return null;
    }

    private static bool IsFileName(ReadOnlySpan<byte> name)
    {
        foreach (var c in name)
        {
            if (!(char.IsAsciiLetterOrDigit((char)c) || c is (byte)'_' or (byte)'/' or (byte)'.' or (byte)'-'))
            {
                return false;
            }
        }

        return true;
    }
}
