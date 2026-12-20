using System.Text.Json;
using Mistgate.Updater.Infrastructure.Json;
using Mistgate.Updater.Installation;
using Mistgate.Updater.Installation.Models;
using Mistgate.Updater.Patches.Models;
using Mistgate.Updater.Protocol.Enums;
using Mistgate.Updater.Protocol.Models;
using Mistgate.Updater.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Updater.Tests;

/// <summary>Whole boot runs against a fake live game: decisions, files on disk and the config the server ends up announcing.</summary>
public sealed class GameDataUpdaterTests
{
    private static readonly IReadOnlyList<PatchFile> Paks = [new PatchFile("Dir.UI_00_202601011200.pak", 100, 7, "1")];

    private static readonly DataInfo InstalledTables = LiveFixture.DataInfo(
        UpdaterHarness.InstalledRevision,
        new Dictionary<string, string> { [UpdaterHarness.TableName] = LiveFixture.Md5(UpdaterHarness.TableContent) });

    [Fact]
    public async Task FirstRunRecordsTheInstalledDataWhenItIsCurrent()
    {
        using var harness = new UpdaterHarness();
        harness.Live
            .ServeRelease(
                UpdaterHarness.InstalledVersion,
                UpdaterHarness.InstalledSubPath,
                InstalledTables,
                Paks,
                UpdaterHarness.InstalledVersion);

        await harness.RunAsync();

        var state = ReadState(harness);
        Assert.Equal(UpdaterHarness.InstalledVersion, state.ClientVersion);
        Assert.Equal(UpdaterHarness.InstalledRevision, state.DataRevision);
        Assert.Equal(Paks, state.NavMeshPaks);
        Assert.False(Directory.Exists(harness.Layout.Previous));

        var stores = harness.Live.Requests.Where(r => r.Method == HttpMethod.Post).Select(r => StoreOf(r.Body)).ToList();
        Assert.Equal(["7", "1"], stores);
    }

    [Fact]
    public async Task NewClientWithAChangedProtocolKeepsTheInstalledDataAndLeavesAReport()
    {
        using var harness = new UpdaterHarness();
        harness.Protocol = new FixedProtocolVerifier(
            new ProtocolVerdict(ProtocolStatus.Differs, "1 protocol difference(s)", ["info_item.proto: message ITEM changed"]));
        harness.Live
            .ServeRelease("1.139.1", "resource/2/new/", InstalledTables, Paks, UpdaterHarness.InstalledVersion, "1.139.1")
            .ServeManifest(UpdaterHarness.InstalledSubPath, Paks);

        await harness.RunAsync();

        Assert.Equal(UpdaterHarness.InstalledVersion, ReadState(harness).ClientVersion);
        Assert.Equal(UpdaterHarness.InstalledSubPath, harness.Config.PatchSubPath);
        Assert.Equal(UpdaterHarness.InstalledVersion, harness.Config.ClientVersions[0]);

        var report = File.ReadAllText(Path.Combine(harness.Layout.WorkDir, "pending-1.139.1.md"));
        Assert.Contains("info_item.proto: message ITEM changed", report);
        Assert.Contains("tools/update", report);
    }

    [Fact]
    public async Task NewClientWithTheSameProtocolIsFollowed()
    {
        using var harness = new UpdaterHarness();
        harness.Protocol = new FixedProtocolVerifier(new ProtocolVerdict(ProtocolStatus.Unchanged, "same", []));
        harness.Live
            .ServeRelease("1.139.1", "resource/1/new/", InstalledTables, Paks, UpdaterHarness.InstalledVersion, "1.139.1")
            .ServeManifest(UpdaterHarness.InstalledSubPath, Paks);

        await harness.RunAsync();

        var state = ReadState(harness);
        Assert.Equal("1.139.1", state.ClientVersion);
        Assert.Equal("resource/1/new/", harness.Config.PatchSubPath);
        Assert.Equal(["1.139.1", UpdaterHarness.InstalledVersion], harness.Config.ClientVersions);

        Assert.Equal(UpdaterHarness.TableContent, File.ReadAllText(Path.Combine(harness.Layout.Tables, UpdaterHarness.TableName)));
        Assert.DoesNotContain(harness.Live.Requests, r => r.Url.EndsWith(".pak", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AnUnreachableLiveGameLeavesEverythingAsItWas()
    {
        using var harness = new UpdaterHarness();

        await harness.RunAsync();

        Assert.False(File.Exists(harness.Layout.StateFile));
        Assert.Equal(UpdaterHarness.InstalledSubPath, harness.Config.PatchSubPath);
        Assert.Equal(UpdaterHarness.TableContent, File.ReadAllText(Path.Combine(harness.Layout.Tables, UpdaterHarness.TableName)));
    }

    [FactWhen(TestAsset.TablePak, TestAsset.PakKey, TestAsset.LiveCaptures)]
    public async Task ANewDataRevisionIsDownloadedVerifiedAndSwappedIn()
    {
        using var harness = new UpdaterHarness();
        harness.Config.Updater.PakAesKey = TestData.PakKey();

        var dataInfo = TestData.ReadLive("datainfo.json", UpdaterJson.Default.DataInfo);
        var location = new PatchLocation(LiveFixture.CdnRoot, "resource/497922/live/");
        harness.Live
            .ServeRelease(UpdaterHarness.InstalledVersion, location.SubPath, dataInfo, Paks, UpdaterHarness.InstalledVersion)
            .ServeManifest(UpdaterHarness.InstalledSubPath, Paks)
            .File(location.TablePakUrl(dataInfo.Revision), File.ReadAllBytes(TestData.TablePak));

        await harness.RunAsync();

        var state = ReadState(harness);
        Assert.Equal(dataInfo.Revision, state.DataRevision);
        Assert.Equal(dataInfo.FilesByName().Count, state.Tables.Count);
        Assert.Equal(dataInfo.Revision, File.ReadAllText(Path.Combine(harness.Layout.Tables, "REVISION")).Trim());
        Assert.True(File.Exists(Path.Combine(harness.Layout.Replaced(InstallationLayout.TablesName), UpdaterHarness.TableName)));
        Assert.False(Directory.Exists(harness.Layout.Staging));
        Assert.Equal(location.SubPath, harness.Config.PatchSubPath);
    }

    private static InstalledData ReadState(UpdaterHarness harness)
    {
        return JsonSerializer.Deserialize(File.ReadAllText(harness.Layout.StateFile), UpdaterJson.Default.InstalledData)!;
    }

    private static string StoreOf(string versionCheckBody)
    {
        using var body = JsonDocument.Parse(versionCheckBody);

        return body.RootElement.GetProperty("StoreType").GetString()!;
    }
}
