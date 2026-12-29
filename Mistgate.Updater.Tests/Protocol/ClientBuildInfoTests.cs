using Mistgate.Updater.Protocol;
using Mistgate.Updater.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Updater.Tests.Protocol;

public sealed class ClientBuildInfoTests
{
    private const string Settings =
        "[Build]\r\nServerInfoURL=\"https://bootstrap.test/env.json\"\nMajorVersion=1\nMinorVersion=20\nPatchVersion=3\r\n";

    [Fact]
    public void TheSettingsFileIsFoundBelowTheInstallFolder()
    {
        using var dir = new TempDirectory();
        var expected = Path.GetFullPath(dir.Write("Launcher/Client/Game/Content/additional/buildversion.ini", Settings));
        dir.Write("Launcher/Client/Game/Content/other/buildversion.ini", Settings);

        Assert.Equal(expected, ClientBuildInfo.FindSettingsFile(dir.Path));
        Assert.Equal(expected, ClientBuildInfo.FindSettingsFile(dir.Combine("Launcher", "Client", "Game")));
    }

    [Fact]
    public void AFolderWithoutAClientHasNoSettingsFile()
    {
        using var dir = new TempDirectory();
        dir.Write("Game/Content/buildversion.ini", Settings);

        Assert.Null(ClientBuildInfo.FindSettingsFile(dir.Path));
        Assert.Null(ClientBuildInfo.FindSettingsFile(dir.Combine("missing")));
    }

    [Fact]
    public void TheVersionIsReadFromTheSettingsFile()
    {
        using var dir = new TempDirectory();
        var path = dir.Write("buildversion.ini", Settings);

        Assert.Equal("1.20.3", ClientBuildInfo.ReadVersionFromSettings(path)?.ToString());
        Assert.Equal("\"https://bootstrap.test/env.json\"", ClientBuildInfo.ReadValues(path)["serverinfourl"]);
    }

    [Fact]
    public void AnIncompleteVersionIsNoVersion()
    {
        using var dir = new TempDirectory();
        var path = dir.Write("buildversion.ini", "[Build]\nMajorVersion=1\nMinorVersion=20\n");

        Assert.Null(ClientBuildInfo.ReadVersionFromSettings(path));
    }
}
