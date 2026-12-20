using CUE4Parse.Encryption.Aes;
using Mistgate.Updater.Exceptions;
using Mistgate.Updater.Paks;
using Mistgate.Updater.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Updater.Tests.Paks;

/// <summary>Real paks of the live game, opened with the operator's key (skipped when not on this machine).</summary>
public sealed class PakOpenerTests
{
    [FactWhen(TestAsset.SoundPak, TestAsset.PakKey)]
    public void AContentPakIsListedAndRead()
    {
        using var pak = PakOpener.OpenLocal(TestData.SoundPak, new FAesKey("0x" + TestData.PakKey()));

        Assert.NotEmpty(pak.ByKey);
        Assert.All(pak.ByKey.Keys, key => Assert.StartsWith("/game/sound/attenuation/", key));

        var asset = pak.Files.First(f => f.Path.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase));
        var bytes = pak.Read(asset);

        // every cooked package starts with the UE package tag
        Assert.Equal([0xC1, 0x83, 0x2A, 0x9E], bytes[..4]);
    }

    [FactWhen(TestAsset.SoundPak)]
    public void AWrongKeyIsReportedAsSuch()
    {
        var wrong = new FAesKey("0x" + new string('0', 64));

        var error = Assert.Throws<UpdateFailedException>(() => PakOpener.OpenLocal(TestData.SoundPak, wrong));
        Assert.Contains("pak key", error.Message);
    }
}
