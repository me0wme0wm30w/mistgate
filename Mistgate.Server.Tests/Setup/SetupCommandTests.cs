using System.Text.Json.Nodes;
using Mistgate.Server.Setup;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Setup;

/// <summary>
/// The setup command against a client installed in a temp folder: it finds the client's build settings below the given
/// folder, writes the version (and host) to appsettings.local.json, points the client on request, and lists what is
/// still missing.
/// </summary>
public sealed class SetupCommandTests : IDisposable
{
    private readonly TempFolder _install = new();
    private readonly TempFolder _server = new();
    private readonly Dictionary<string, string?> _savedEnv = [];

    public SetupCommandTests()
    {
        foreach (System.Collections.DictionaryEntry entry in Environment.GetEnvironmentVariables())
        {
            if (entry.Key is string key && key.StartsWith("Mistgate", StringComparison.OrdinalIgnoreCase))
            {
                _savedEnv[key] = entry.Value as string;
                Environment.SetEnvironmentVariable(key, null);
            }
        }

        _server.Write("appsettings.json", """{ "Mistgate": { "HttpPort": 9090 } }""");
    }

    public void Dispose()
    {
        foreach (var (key, value) in _savedEnv)
        {
            Environment.SetEnvironmentVariable(key, value);
        }

        _install.Dispose();
        _server.Dispose();
    }

    [Fact]
    public async Task The_client_version_is_written_and_the_client_left_alone()
    {
        var settings = _install.Write(TestClientInstall.SettingsPath, TestClientInstall.Settings("1.20.3"));
        var output = new StringWriter();

        var exit = await SetupCommand.RunAsync(Options(pointClient: false), output);

        Assert.Equal(0, exit);
        Assert.Equal("""["1.20.3"]""", LocalSettings()["ClientVersions"]!.ToJsonString());
        Assert.Null(LocalSettings()["PublicHost"]);
        Assert.Equal(TestClientInstall.Settings("1.20.3"), File.ReadAllText(settings));
        Assert.Contains("client 1.20.3", output.ToString());
        Assert.Contains("created", output.ToString());
        Assert.Contains("game data tables missing", output.ToString());
    }

    [Fact]
    public async Task Pointing_the_client_uses_the_host_and_the_configured_http_port()
    {
        var settings = _install.Write(TestClientInstall.SettingsPath, TestClientInstall.Settings());
        _server.Write("appsettings.local.json", """{ "Mistgate": { "BootstrapFieldPrefix": "Test" } }""");
        var output = new StringWriter();

        var exit = await SetupCommand.RunAsync(Options(host: "203.0.113.10"), output);

        Assert.Equal(0, exit);
        Assert.Contains("ServerInfoURL=\"http://203.0.113.10:9090/env/WIN/env.json\"", File.ReadAllText(settings));
        Assert.Equal(TestClientInstall.Settings(), File.ReadAllText(settings + ClientServerInfoPointer.BackupSuffix));
        Assert.Equal("203.0.113.10", LocalSettings()["PublicHost"]!.GetValue<string>());
        Assert.Equal("Test", LocalSettings()["BootstrapFieldPrefix"]!.GetValue<string>());
        Assert.Contains("updated", output.ToString());
        Assert.DoesNotContain("BootstrapFieldPrefix is not set", output.ToString());
    }

    [Fact]
    public async Task Without_a_host_the_client_is_pointed_at_this_machine()
    {
        var settings = _install.Write(TestClientInstall.SettingsPath, TestClientInstall.Settings());

        await SetupCommand.RunAsync(Options(), new StringWriter());

        Assert.Contains("ServerInfoURL=\"http://127.0.0.1:9090/env/WIN/env.json\"", File.ReadAllText(settings));
    }

    [Fact]
    public async Task A_folder_without_a_client_fails_and_writes_nothing()
    {
        var output = new StringWriter();

        var exit = await SetupCommand.RunAsync(Options(), output);

        Assert.Equal(1, exit);
        Assert.Contains("no client build settings file", output.ToString());
        Assert.False(File.Exists(_server.Combine("appsettings.local.json")));
    }

    [Theory]
    [InlineData("")]
    [InlineData("--host 203.0.113.10")]
    [InlineData("--client")]
    [InlineData("--client x --unknown")]
    [InlineData("--client x --host")]
    public void Invalid_command_lines_are_refused(string commandLine)
    {
        var args = commandLine.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        Assert.Null(SetupCommand.Parse(args, _server.Path, _server.Path));
    }

    [Fact]
    public void A_full_command_line_is_parsed()
    {
        var options = SetupCommand.Parse(
            ["--client", "C:/Games/Client", "--host", "10.0.0.5", "--point-client", "--Mistgate:HttpPort=9000"],
            _server.Path,
            _server.Path);

        Assert.NotNull(options);
        Assert.Equal("C:/Games/Client", options.ClientDir);
        Assert.Equal("10.0.0.5", options.Host);
        Assert.True(options.PointClient);
        Assert.Equal(["--Mistgate:HttpPort=9000"], options.Overrides);
    }

    [Fact]
    public void A_pak_key_and_a_pak_key_file_together_are_rejected()
    {
        var options = SetupCommand.Parse(
            ["--client", "C:/Games/Client", "--pak-key", "00", "--pak-key-file", "key.txt"],
            _server.Path,
            _server.Path);

        Assert.Null(options);
    }

    [Fact]
    public async Task Harvesting_needs_the_official_url_when_the_client_already_points_at_a_server()
    {
        _install.Write(
            TestClientInstall.SettingsPath,
            TestClientInstall.Settings().Replace(TestClientInstall.OfficialUrl, "http://127.0.0.1:8080/env/WIN/env.json"));
        var options = Options(pointClient: false) with { PakKey = new string('0', 64) };
        var output = new StringWriter();

        var exit = await SetupCommand.RunAsync(options, output);

        Assert.Equal(1, exit);
        Assert.Contains("--env-url", output.ToString());
        Assert.False(File.Exists(_server.Combine("appsettings.local.json")));
    }

    private SetupOptions Options(string? host = null, bool pointClient = true)
    {
        return new SetupOptions(_install.Path, host, pointClient, null, null, null, _server.Path, _server.Combine("GameData"), []);
    }

    private JsonNode LocalSettings()
    {
        return JsonNode.Parse(File.ReadAllText(_server.Combine("appsettings.local.json")))!["Mistgate"]!;
    }
}
