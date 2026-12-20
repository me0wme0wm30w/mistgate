using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace Mistgate.Net.Crypto;

/// <summary>
/// Client→server packet cipher of the stock client. Server→client traffic is not encrypted.
///
/// Wire format of an encrypted frame (plain frame = 17-byte header + body, see <see cref="PacketFrame"/>):
///   plain length L (header field, offset 0) is left unchanged inside the ciphertext.
///   padded length P = ((L + 14) &amp; ~15) + 1   (always 16·k + 1); pad bytes are 0x04.
///   bytes  0..15  : AES-128-ECB(plain[0..15])                       (block 0: length, flag, cmd, nonce, reserved)
///   byte   16     : check byte computed from ciphertext block 0 (replaces the header's check byte)
///   bytes 17..P-1 : AES-128 "CBC" over 16-byte blocks; block i is XORed with the previous CIPHERTEXT block
///                   before encryption; the chain starts with ciphertext block 0 (byte 16 is not part of it).
///   nonce (offset 7, u64) = per-socket counter + time-derived value; the server need not check it.
/// The 16-byte key is supplied by the host (<see cref="PacketCipherKey"/>). Only the Gateway socket is encrypted;
/// the Front socket stays plain.
/// </summary>
public sealed class PacketCipher : IDisposable
{
    private const int BlockSize = 16;
    private const int CheckByteOffset = 16;
    private const int ChainStart = 17;
    private const byte PadByte = 4;
    private const byte CheckMode2Bias = 0x49;
    private const int HeaderReservedOffset = 15;

    private readonly Aes _aes;

    public PacketCipher(PacketCipherKey key) : this(key.Bytes) { }

    public PacketCipher(byte[] key16)
    {
        if (key16.Length != BlockSize)
        {
            throw new ArgumentException("AES-128 key must be 16 bytes", nameof(key16));
        }

        _aes = Aes.Create();
        _aes.Key = key16.ToArray();
    }

    /// <summary>
    /// Key from a text: its first 16 single-byte characters ('?' for unmappable ones), zero-padded if shorter.
    /// </summary>
    public static byte[] KeyFromText(string text)
    {
        var key = new byte[BlockSize];
        var singleByte = Encoding.Latin1.GetBytes(text);
        Array.Copy(singleByte, key, Math.Min(BlockSize, singleByte.Length));

        return key;
    }

    /// <summary>Encrypted wire size of a plain frame of length <paramref name="plainLength"/>.</summary>
    public static int WireLength(int plainLength) => ((plainLength + 14) & ~15) + 1;

    /// <summary>Check byte of an encrypted frame (mode 1; the mode 2 variant adds 0x49 and maps 0 to 2).</summary>
    public static byte CheckByte(ReadOnlySpan<byte> cipherBlock0, int mode = 1)
    {
        var block = cipherBlock0;
        int sum = block[0] + block[1] + block[2] - block[3]
                + block[4] + block[5] - block[6]
                + block[7] + block[8] - block[9]
                + block[10] + block[11] - block[12]
                + block[13] + block[14] + block[15];

        if (mode == 2)
        {
            var biased = (byte)(sum + CheckMode2Bias);
            return biased == 0 ? (byte)2 : biased;
        }

        var check = (byte)sum;

        return check > 1 ? check : (byte)1;
    }

    /// <summary>
    /// Try to take one encrypted frame from <paramref name="buffer"/>.
    /// Returns false if more bytes are needed. On success <paramref name="plainFrame"/> holds the original
    /// plain frame (length L, header check byte restored to 0) ready for <see cref="PacketFrame.TryRead"/>.
    /// </summary>
    public bool TryDecryptFrame(ReadOnlySpan<byte> buffer, out int consumed, out byte[] plainFrame, out bool checkOk)
    {
        consumed = 0;
        plainFrame = Array.Empty<byte>();
        checkOk = false;

        if (buffer.Length < BlockSize)
        {
            return false;
        }

        Span<byte> firstBlock = stackalloc byte[BlockSize];
        _aes.DecryptEcb(buffer[..BlockSize], firstBlock, PaddingMode.None);

        int plainLength = BinaryPrimitives.ReadInt32LittleEndian(firstBlock);
        if (plainLength < PacketFrame.HeaderSize || plainLength > PacketFrame.MaxIncoming * 4)
        {
            throw new InvalidDataException(
                $"bad encrypted frame length {plainLength} (wrong key or not encrypted)");
        }

        int wireLength = WireLength(plainLength);
        if (buffer.Length < wireLength)
        {
            return false;
        }

        var output = new byte[wireLength];
        firstBlock.CopyTo(output);

        var cipherBlock0 = buffer[..BlockSize];
        byte check = buffer[CheckByteOffset];
        checkOk = check == CheckByte(cipherBlock0, 1) || check == CheckByte(cipherBlock0, 2);
        output[CheckByteOffset] = 0;

        DecryptChain(buffer, output, wireLength);

        plainFrame = plainLength == wireLength ? output : output.AsSpan(0, plainLength).ToArray();
        consumed = wireLength;

        return true;
    }

    /// <summary>
    /// Encrypt a plain frame exactly like the client (mode 1); used by test clients / self-tests.
    /// The nonce at offset 7 is left as supplied.
    /// </summary>
    public byte[] EncryptFrame(ReadOnlySpan<byte> plainFrame, int mode = 1)
    {
        int plainLength = plainFrame.Length;
        int wireLength = WireLength(plainLength);
        var buffer = new byte[Math.Max(wireLength, plainLength)];

        plainFrame.CopyTo(buffer);
        for (int i = plainLength; i < wireLength; i++)
        {
            buffer[i] = PadByte;
        }

        var firstBlock = buffer.AsSpan(0, BlockSize);
        _aes.EncryptEcb(firstBlock, firstBlock, PaddingMode.None);
        buffer[CheckByteOffset] = CheckByte(firstBlock, mode);

        int previous = 0;
        for (int offset = ChainStart; offset + BlockSize <= wireLength; offset += BlockSize)
        {
            var current = buffer.AsSpan(offset, BlockSize);
            for (int j = 0; j < BlockSize; j++)
            {
                current[j] ^= buffer[previous + j];
            }

            _aes.EncryptEcb(current, current, PaddingMode.None);
            previous = offset;
        }

        return wireLength == buffer.Length ? buffer : buffer.AsSpan(0, wireLength).ToArray();
    }

    /// <summary>
    /// Heuristic for auto-detect on the first bytes of a connection: true if the first 16 bytes look like a
    /// PLAIN header (sane length and the reserved/check bytes zero), i.e. the client sends unencrypted frames.
    /// </summary>
    public static bool LooksPlain(ReadOnlySpan<byte> first17)
    {
        if (first17.Length < PacketFrame.HeaderSize)
        {
            return false;
        }

        int length = BinaryPrimitives.ReadInt32LittleEndian(first17);

        return length >= PacketFrame.HeaderSize
            && length <= PacketFrame.MaxIncoming
            && first17[HeaderReservedOffset] == 0
            && first17[CheckByteOffset] == 0;
    }

    public void Dispose() => _aes.Dispose();

    /// <summary>Decrypts the chained blocks after the check byte: P_i = D(C_i) ^ C_{i-1}, C_{-1} = cipher block 0.</summary>
    private void DecryptChain(ReadOnlySpan<byte> buffer, byte[] output, int wireLength)
    {
        int blocks = (wireLength - ChainStart) / BlockSize;
        if (blocks <= 0)
        {
            return;
        }

        var body = output.AsSpan(ChainStart, blocks * BlockSize);
        _aes.DecryptEcb(buffer.Slice(ChainStart, blocks * BlockSize), body, PaddingMode.None);

        for (int i = 0; i < blocks; i++)
        {
            var previous = i == 0
                ? buffer[..BlockSize]
                : buffer.Slice(ChainStart + (i - 1) * BlockSize, BlockSize);
            var current = body.Slice(i * BlockSize, BlockSize);

            for (int j = 0; j < BlockSize; j++)
            {
                current[j] ^= previous[j];
            }
        }
    }
}
