using Microsoft.Extensions.Logging.Abstractions;
using Mistgate.Config;
using Mistgate.Updater.Exceptions;
using Mistgate.Updater.Infrastructure.Http;
using Mistgate.Updater.Live;
using Mistgate.Updater.Live.Models;
using Mistgate.Updater.Patches.Models;
using Mistgate.Updater.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Updater.Tests.Live;

public sealed class LiveReleaseSourceTests
{
    private static readonly DataInfo Tables = LiveFixture.DataInfo("5", new Dictionary<string, string> { ["A.csv"] = "00" });
    private static readonly IReadOnlyList<PatchFile> Paks = [new PatchFile("Dir_00_202601011200.pak", 10, 1, null)];

    [Fact]
    public async Task TheNewestReleasedVersionTheServiceAcceptsIsLive()
    {
        var live = new FakeLiveService().ServeRelease("1.139.1", "resource/5/abc/", Tables, Paks, "1.138.1", "1.139.1", "1.140.1");

        var release = await Source(live).GetAsync(ClientVersion.Parse("1.138.1"), CancellationToken.None);

        Assert.Equal(ClientVersion.Parse("1.139.1"), release.Version);
        Assert.Equal("resource/5/abc/", release.Location.SubPath);
        Assert.Equal("5", release.DataInfo.Revision);
        Assert.Equal(Paks, release.Paks);
        Assert.DoesNotContain(live.Requests, r => r.Url.Contains("stage", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ARejectedStoreFallsBackToGooglePlay()
    {
        var live = new FakeLiveService().ServeRelease("1.138.1", "resource/5/abc/", Tables, Paks, "1.138.1");

        await Source(live).GetAsync(ClientVersion.Parse("1.138.1"), CancellationToken.None);

        var posts = live.Requests.Where(r => r.Method == HttpMethod.Post).ToList();
        Assert.Equal(2, posts.Count);
        Assert.Contains("\"StoreType\":\"7\"", posts[0].Body);
        Assert.Contains("\"StoreType\":\"1\"", posts[1].Body);
    }

    [Fact]
    public async Task AnInstalledVersionMissingFromEnvJsonIsAnError()
    {
        var live = new FakeLiveService().ServeRelease("1.139.1", "resource/5/abc/", Tables, Paks, "1.139.1");

        var source = Source(live);

        await Assert.ThrowsAsync<UpdateFailedException>(() => source.GetAsync(ClientVersion.Parse("1.138.1"), CancellationToken.None));
    }

    private static LiveReleaseSource Source(FakeLiveService live)
    {
        var settings = new UpdaterSettings { EnvUrl = LiveFixture.EnvUrl };
        var http = new LiveHttpClient(new HttpClient(live), settings, NullLogger<LiveHttpClient>.Instance);
        var versionCheck = new VersionCheckClient(http, settings, NullLogger<VersionCheckClient>.Instance);

        return new LiveReleaseSource(http, versionCheck, settings, NullLogger<LiveReleaseSource>.Instance);
    }
}
