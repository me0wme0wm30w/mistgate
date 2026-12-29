using Mistgate.GameData;
using Mistgate.Net;
using Mistgate.Net.Crypto;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Net;

/// <summary>Client→server frame cipher: wire layout round trip and the key taken from the operator's game
/// data.</summary>
public sealed class PacketCipherTests
{
    private static readonly PacketCipherKey TestKey = PacketCipherKey.FromText("0123456789abcdef");

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(15)]
    [InlineData(16)]
    [InlineData(83)]
    public void Encrypted_frame_decrypts_to_the_plain_frame(int bodyLength)
    {
        var body = Enumerable.Range(0, bodyLength).Select(i => (byte)(i * 7 + 1)).ToArray();
        var plain = PacketFrame.Write(60001, body);
        using var cipher = new PacketCipher(TestKey);

        var wire = cipher.EncryptFrame(plain);
        var decryptedOk = cipher.TryDecryptFrame(wire, out int consumed, out var decrypted, out bool checkOk);

        Assert.Equal(PacketCipher.WireLength(plain.Length), wire.Length);
        Assert.NotEqual(0, wire[16]);
        Assert.True(decryptedOk);
        Assert.True(checkOk);
        Assert.Equal(wire.Length, consumed);
        Assert.Equal(plain, decrypted);
    }

    [Fact]
    public void Reader_accepts_plain_and_encrypted_connections()
    {
        var plain = PacketFrame.Write(60001, [1, 2, 3]);
        using var cipher = new PacketCipher(TestKey);
        var plainReader = new InboundFrameReader(cipher);
        var encryptedReader = new InboundFrameReader(cipher);

        var plainRead = plainReader.TryRead(plain, out _, out var plainFrame);
        var encryptedRead = encryptedReader.TryRead(cipher.EncryptFrame(plain), out _, out var encryptedFrame);

        Assert.True(plainRead);
        Assert.False(plainReader.Encrypted);
        Assert.True(encryptedRead);
        Assert.True(encryptedReader.Encrypted);
        Assert.Equal(plainFrame.Command, encryptedFrame.Command);
        Assert.Equal(plainFrame.Body.ToArray(), encryptedFrame.Body.ToArray());
    }

    [GameDataFact]
    public void Key_comes_from_the_game_data_when_present()
    {
        // Skipped when the tables are not populated.
        if (BuiltinStrings.English(TestServer.Data, BuiltinStrings.PacketKeyId) is not { } text) return;

        var key = PacketCipherKey.FromText(text);

        Assert.Equal(16, key.Bytes.Length);
        Assert.Contains(key.Bytes, keyByte => keyByte != 0);
    }
}
