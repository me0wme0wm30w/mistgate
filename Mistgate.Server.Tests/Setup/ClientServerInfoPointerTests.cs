using Mistgate.Server.Setup;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Setup;

/// <summary>Pointing a client at the server changes only its ServerInfoURL value and keeps the original file once.</summary>
public sealed class ClientServerInfoPointerTests : IDisposable
{
    private readonly TempFolder _install = new();

    public void Dispose() => _install.Dispose();

    [Fact]
    public void Only_the_url_changes_and_quotes_and_line_endings_stay()
    {
        var original = TestClientInstall.Settings();
        var path = _install.Write(TestClientInstall.SettingsPath, original);

        var previous = ClientServerInfoPointer.Point(path, "http://10.0.0.5:8080/env/WIN/env.json");

        Assert.Equal(TestClientInstall.OfficialUrl, previous);
        var expected = original.Replace(TestClientInstall.OfficialUrl, "http://10.0.0.5:8080/env/WIN/env.json");
        Assert.Equal(expected, File.ReadAllText(path));
        Assert.Equal(original, File.ReadAllText(path + ClientServerInfoPointer.BackupSuffix));
    }

    [Fact]
    public void A_second_run_keeps_the_first_backup()
    {
        var original = TestClientInstall.Settings();
        var path = _install.Write(TestClientInstall.SettingsPath, original);

        ClientServerInfoPointer.Point(path, "http://10.0.0.5:8080/env/WIN/env.json");
        var previous = ClientServerInfoPointer.Point(path, "http://10.0.0.6:8080/env/WIN/env.json");

        Assert.Equal("http://10.0.0.5:8080/env/WIN/env.json", previous);
        Assert.Contains("ServerInfoURL=\"http://10.0.0.6:8080/env/WIN/env.json\"\n", File.ReadAllText(path));
        Assert.Equal(original, File.ReadAllText(path + ClientServerInfoPointer.BackupSuffix));
    }

    [Fact]
    public void An_unquoted_value_on_a_crlf_line_stays_unquoted()
    {
        var path = _install.Write("buildversion.ini", "[Build]\r\nServerInfoURL=http://old.test/env.json\r\nMajorVersion=1\r\n");

        ClientServerInfoPointer.Point(path, "http://127.0.0.1:8080/env/WIN/env.json");

        Assert.Equal("[Build]\r\nServerInfoURL=http://127.0.0.1:8080/env/WIN/env.json\r\nMajorVersion=1\r\n", File.ReadAllText(path));
    }

    [Fact]
    public void A_file_without_the_setting_is_left_alone()
    {
        var path = _install.Write("buildversion.ini", "[Build]\nMajorVersion=1\n");

        Assert.Null(ClientServerInfoPointer.Point(path, "http://127.0.0.1:8080/env/WIN/env.json"));
        Assert.Equal("[Build]\nMajorVersion=1\n", File.ReadAllText(path));
        Assert.False(File.Exists(path + ClientServerInfoPointer.BackupSuffix));
    }

    [Fact]
    public void The_url_is_the_pc_bootstrap_document_of_this_server()
    {
        Assert.Equal("http://203.0.113.10:9090/env/WIN/env.json", ClientServerInfoPointer.ServerInfoUrl("203.0.113.10", 9090));
    }
}
