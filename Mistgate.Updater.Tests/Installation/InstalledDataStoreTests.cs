using Mistgate.Config;
using Mistgate.Updater.Exceptions;
using Mistgate.Updater.Installation;
using Mistgate.Updater.Patches.Models;
using Mistgate.Updater.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Updater.Tests.Installation;

public sealed class InstalledDataStoreTests
{
    [Fact]
    public void WithoutAStateFileTheInstallationIsDescribedFromConfigAndDisk()
    {
        using var dir = new TempDirectory();
        dir.Write("tables/REVISION", "42\n");
        dir.Write("tables/A.csv", "a");
        var config = new ServerConfig
        {
            ClientVersions = ["1.138.1", "1.138.1"],
            PatchSubPath = "resource/42/x/",
            PatchRootUrl = "https://cdn.test/",
        };

        var installed = new InstalledDataStore(new InstallationLayout(dir.Path)).Bootstrap(config);

        Assert.Equal("1.138.1", installed.ClientVersion);
        Assert.Equal("42", installed.DataRevision);
        Assert.Equal("resource/42/x/", installed.PatchSubPath);
        Assert.Equal("https://cdn.test/", installed.PatchRootUrl);
        Assert.Equal(LiveFixture.Md5("a"), Assert.Single(installed.Tables).Value);
    }

    [Fact]
    public void TheStateFileRoundTrips()
    {
        using var dir = new TempDirectory();
        var layout = new InstallationLayout(dir.Path);
        var store = new InstalledDataStore(layout);
        var saved = new InstalledDataStore(layout).Bootstrap(new ServerConfig { ClientVersions = ["1.2.1"] }) with
        {
            NavMeshPaks = [new PatchFile("Dir_00_202601011200.pak", 5, 9, "1")],
        };

        InstalledDataStore.Save(saved, layout.StateFile);
        var loaded = store.Load()!;

        Assert.Equal(saved.ClientVersion, loaded.ClientVersion);
        Assert.Equal(saved.NavMeshPaks, loaded.NavMeshPaks);
        Assert.Equal(saved.UpdatedUtc, loaded.UpdatedUtc);
    }

    [Fact]
    public void ACorruptStateFileIsReportedNotThrownRaw()
    {
        using var dir = new TempDirectory();
        dir.Write("update-state.json", "{ not json");

        Assert.Throws<UpdateFailedException>(() => new InstalledDataStore(new InstallationLayout(dir.Path)).Load());
    }
}
