using System.Text;
using Mistgate.Updater.Infrastructure.Json;
using Mistgate.Updater.Patches;
using Mistgate.Updater.Patches.Models;
using Mistgate.Updater.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Updater.Tests.Patches;

/// <summary>The manifest checksum: zlib CRC-32 of a pak's last 1024 bytes.</summary>
public sealed class PatchFileVerifierTests
{
    [Fact]
    public void AShortFileIsHashedWhole()
    {
        using var dir = new TempDirectory();
        var path = dir.Write("short.bin", "123456789");

        Assert.Equal(0xCBF43926u, PatchFileVerifier.TailCrc(path));
    }

    [Fact]
    public void OnlyTheLast1024BytesCount()
    {
        using var dir = new TempDirectory();
        var tail = Encoding.ASCII.GetBytes(new string('t', PatchFileVerifier.TailLength));
        var firstPath = dir.Combine("a.bin");
        var secondPath = dir.Combine("b.bin");
        File.WriteAllBytes(firstPath, [.. Enumerable.Repeat((byte)1, 5000), .. tail]);
        File.WriteAllBytes(secondPath, [.. Enumerable.Repeat((byte)2, 300), .. tail]);

        Assert.Equal(PatchFileVerifier.TailCrc(firstPath), PatchFileVerifier.TailCrc(secondPath));
        Assert.True(PatchFileVerifier.Matches(
            firstPath,
            new PatchFile("a.bin", 6024, PatchFileVerifier.TailCrc(secondPath), null)));
        Assert.False(PatchFileVerifier.Matches(
            firstPath,
            new PatchFile("a.bin", 6023, PatchFileVerifier.TailCrc(secondPath), null)));
    }

    [FactWhen(TestAsset.SoundPak, TestAsset.LiveCaptures)]
    public void ARealPakMatchesItsManifestEntry()
    {
        var manifest = TestData.ReadLive("PatchInfo.json", UpdaterJson.Default.PatchInfoDocument);
        var entry = manifest.PatchInfos.Files().Single(f => f.FileName == TestData.SoundPakName);

        Assert.True(PatchFileVerifier.Matches(TestData.SoundPak, entry));
    }
}
