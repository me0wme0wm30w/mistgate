using CUE4Parse.Encryption.Aes;
using Microsoft.Extensions.Logging.Abstractions;
using Mistgate.Config;
using Mistgate.Updater.Infrastructure.Http;
using Mistgate.Updater.NavMesh;
using Mistgate.Updater.Paks;
using Mistgate.Updater.Patches;
using Mistgate.Updater.Patches.Models;
using Mistgate.Updater.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Updater.Tests.NavMesh;

/// <summary>A navmesh file rebuilt from the map in a real content pak is byte-identical to the one the server ships.</summary>
public sealed class NavMeshBuilderTests
{
    [FactWhen(TestAsset.ClientPatches, TestAsset.PakKey, TestAsset.GameData)]
    public async Task AMapIsRebuiltExactly()
    {
        var pakPath = Path.Combine(TestData.ClientPatches, TestData.MapPakName);
        var manifest = new PatchFile(TestData.MapPakName, new FileInfo(pakPath).Length, PatchFileVerifier.TailCrc(pakPath), null);
        var settings = new UpdaterSettings { LocalPaksDir = TestData.ClientPatches };

        // the CDN is never asked: the pak is read from the local folder
        var http = new LiveHttpClient(new HttpClient(new FakeLiveService()), settings, NullLogger<LiveHttpClient>.Instance);
        var opener = new PakOpener(http, settings);
        using var paks = new ContentPaks(
            opener,
            new FAesKey("0x" + TestData.PakKey()),
            new PatchLocation("https://cdn.test/", "resource/0/x/"),
            [manifest],
            CancellationToken.None);

        var maps = NavMeshSources.Load(Path.Combine(TestData.GameDataDir, "tables"))[TestData.MapNavMeshFile];
        var built = await NavMeshBuilder.BuildAsync(maps, paks, CancellationToken.None);

        var shipped = await File.ReadAllBytesAsync(Path.Combine(TestData.GameDataDir, "navmesh", TestData.MapNavMeshFile));
        Assert.NotNull(built);
        Assert.Equal(shipped, built);
    }
}
