namespace Mistgate.Net.Crypto;

/// <summary>
/// Drop-in replacement for <see cref="PacketFrame.TryRead"/> on client→server streams that may be encrypted.
/// Per connection it auto-detects on the first frame: byte 16 of an encrypted frame is the check byte (never 0),
/// of a plain frame it is 0. So clients that send encrypted and plain frames both work.
/// One instance per Session (holds the detected mode).
/// </summary>
public sealed class InboundFrameReader
{
    private const int CheckByteOffset = 16;

    private readonly PacketCipher _cipher;
    private bool? _encrypted;

    public InboundFrameReader(PacketCipher cipher) => _cipher = cipher;

    /// <summary>null until the first frame was seen.</summary>
    public bool? Encrypted => _encrypted;

    /// <summary>Number of received frames whose check byte did not match (diagnostics).</summary>
    public int BadChecks { get; private set; }

    public bool TryRead(ReadOnlySpan<byte> buffer, out int consumed, out PacketFrame frame)
    {
        consumed = 0;
        frame = default;

        if (_encrypted is null)
        {
            if (buffer.Length < PacketFrame.HeaderSize)
            {
                return false;
            }

            _encrypted = buffer[CheckByteOffset] != 0;
        }

        if (_encrypted == false)
        {
            return PacketFrame.TryRead(buffer, out consumed, out frame);
        }

        if (!_cipher.TryDecryptFrame(buffer, out consumed, out var plain, out bool checkOk))
        {
            return false;
        }

        if (!checkOk)
        {
            BadChecks++;
        }

        if (!PacketFrame.TryRead(plain, out _, out frame))
        {
            throw new InvalidDataException("decrypted frame incomplete");
        }

        return true;
    }
}
