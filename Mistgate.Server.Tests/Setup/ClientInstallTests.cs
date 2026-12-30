using Mistgate.Server.Setup;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Setup;

/// <summary>What setup reads from an installed client: version, official bootstrap URL, paks folder and executable.</summary>
public sealed class ClientInstallTests : IDisposable
{
    private const string PointedSettings = "[/Script/Game.BuildVersion]\nServerInfoURL=\"http://127.0.0.1:8080/env/WIN/env.json\"\n"
        + "MajorVersion=1\nMinorVersion=2\nPatchVersion=3\n";

    private readonly TempFolder _install = new();

    public void Dispose()
    {
        _install.Dispose();
    }

    [Fact]
    public void An_official_client_tells_its_url_paks_folder_and_largest_executable()
    {
        _install.Write(TestClientInstall.SettingsPath, TestClientInstall.Settings());
        _install.Write("Client/Game/Patches/a.pak", "x");
        _install.Write("Client/Game/Binaries/Win64/Game.exe", new string('x', 100));
        _install.Write("Client/Game/Binaries/Win64/Helper.exe", "x");

        var client = ClientInstall.Find(_install.Path, out _);

        Assert.NotNull(client);
        Assert.Contains("client", client.SettingsFile, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(TestClientInstall.OfficialUrl, client.OfficialServerInfoUrl);
        Assert.Equal(Path.GetFullPath(_install.Combine("Client", "Game", "Patches")), client.PaksDir);
        Assert.Equal("Game.exe", Path.GetFileName(client.ExePath));
    }

    [Fact]
    public void A_client_pointed_at_a_server_without_the_original_copy_has_no_official_url()
    {
        _install.Write(TestClientInstall.SettingsPath, PointedSettings);

        var client = ClientInstall.Find(_install.Path, out _);

        Assert.NotNull(client);
        Assert.Equal("", client.OfficialServerInfoUrl);
        Assert.Equal("", client.PaksDir);
        Assert.Equal("", client.ExePath);
    }

    [Fact]
    public void A_pointed_client_reads_the_official_url_from_the_original_copy()
    {
        _install.Write(TestClientInstall.SettingsPath, PointedSettings);
        _install.Write(TestClientInstall.SettingsPath + ClientServerInfoPointer.BackupSuffix, TestClientInstall.Settings());

        var client = ClientInstall.Find(_install.Path, out _);

        Assert.Equal(TestClientInstall.OfficialUrl, client?.OfficialServerInfoUrl);
    }

    [Fact]
    public void A_folder_without_a_client_is_reported()
    {
        Assert.Null(ClientInstall.Find(_install.Path, out var error));
        Assert.Contains("no client build settings file", error);
    }
}
