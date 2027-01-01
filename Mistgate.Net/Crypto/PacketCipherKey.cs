namespace Mistgate.Net.Crypto;

/// <summary>
/// The 16-byte AES key of the client→server packet cipher. The host provides it from the operator's game data
/// (it is not part of this repository).
/// </summary>
public sealed class PacketCipherKey
{
    private const int KeySize = 16;

    private readonly byte[] _bytes;

    public PacketCipherKey(byte[] bytes)
    {
        if (bytes.Length != KeySize)
        {
            throw new ArgumentException("AES-128 key must be 16 bytes", nameof(bytes));
        }

        _bytes = bytes.ToArray();
    }

    /// <summary>A copy of the key bytes.</summary>
    public byte[] Bytes => _bytes.ToArray();

    /// <summary>Key from a text (see <see cref="PacketCipher.KeyFromText"/>).</summary>
    public static PacketCipherKey FromText(string text) => new(PacketCipher.KeyFromText(text));

    /// <summary>Key from a 32-character hex string (16 bytes).</summary>
    public static PacketCipherKey FromHex(string hex) => new(Convert.FromHexString(hex.Trim()));
}
