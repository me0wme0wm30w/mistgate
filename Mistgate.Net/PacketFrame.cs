using System.Buffers.Binary;

namespace Mistgate.Net;

/// <summary>
/// Wire frame of the Front and Gateway sockets:
///
///   off  size  field
///   0    4     total length, little-endian, INCLUDING this 17-byte header
///   4    1     flag byte
///   5    2     command id (PacketType), little-endian
///   7    8     request id / nonce (0 normally; a cipher nonce on encrypted sockets)
///   15   1     reserved (0)
///   16   1     checksum byte on encrypted sockets, otherwise 0
///   17   ..    protobuf body
///
/// The client caps outgoing packets at 0x2000 bytes and incoming at 0x4000 bytes.
/// </summary>
public readonly record struct PacketFrame(
    ushort Command,
    byte Flag,
    ulong RequestId,
    byte Reserved,
    byte Check,
    ReadOnlyMemory<byte> Body)
{
    public const int HeaderSize = 17;

    /// <summary>What the client will send us.</summary>
    public const int MaxIncoming = 0x2000;

    /// <summary>What the client accepts from us.</summary>
    public const int MaxOutgoing = 0x4000;

    private const int LengthSize = 4;
    private const int FlagOffset = 4;
    private const int CommandOffset = 5;
    private const int RequestIdOffset = 7;
    private const int ReservedOffset = 15;
    private const int CheckOffset = 16;

    public static bool TryRead(ReadOnlySpan<byte> buffer, out int consumed, out PacketFrame frame)
    {
        consumed = 0;
        frame = default;

        if (buffer.Length < LengthSize)
        {
            return false;
        }

        int length = BinaryPrimitives.ReadInt32LittleEndian(buffer);
        if (length < HeaderSize || length > MaxIncoming * 4)
        {
            throw new InvalidDataException($"bad frame length {length}");
        }

        if (buffer.Length < length)
        {
            return false;
        }

        var header = buffer[..HeaderSize];
        frame = new PacketFrame(
            BinaryPrimitives.ReadUInt16LittleEndian(header[CommandOffset..]),
            header[FlagOffset],
            BinaryPrimitives.ReadUInt64LittleEndian(header[RequestIdOffset..]),
            header[ReservedOffset],
            header[CheckOffset],
            buffer[HeaderSize..length].ToArray());
        consumed = length;

        return true;
    }

    public static byte[] Write(ushort command, ReadOnlySpan<byte> body, byte flag = 0, ulong requestId = 0)
    {
        int length = HeaderSize + body.Length;
        if (length > MaxOutgoing)
        {
            throw new InvalidOperationException(
                $"packet {command} too large for client ({length} > {MaxOutgoing})");
        }

        var buffer = new byte[length];
        BinaryPrimitives.WriteInt32LittleEndian(buffer, length);
        buffer[FlagOffset] = flag;
        BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(CommandOffset), command);
        BinaryPrimitives.WriteUInt64LittleEndian(buffer.AsSpan(RequestIdOffset), requestId);
        body.CopyTo(buffer.AsSpan(HeaderSize));

        return buffer;
    }
}
