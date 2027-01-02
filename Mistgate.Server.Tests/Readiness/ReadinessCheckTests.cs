using Mistgate.Config;
using Mistgate.Server.Readiness;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Readiness;

/// <summary>
/// The startup checklist: each missing operator input is reported once with its fix, a complete setup reports nothing, and
/// only missing tables keep the server from starting.
/// </summary>
public sealed class ReadinessCheckTests : IDisposable
{
    private readonly TempFolder _gameData = new();

    public void Dispose() => _gameData.Dispose();

    [Fact]
    public void A_complete_setup_is_ready_with_nothing_to_report()
    {
        WriteGameData();

        var problems = ReadinessCheck.Run(new ReadinessContext(CompleteConfig(), _gameData.Path, HasAdminAccount: true));

        Assert.Empty(problems);
        Assert.True(ReadinessReport.IsReady(problems));
        Assert.Equal("readiness: ready, nothing missing", Assert.Single(ReadinessReport.Lines(problems)));
    }

    [Fact]
    public void Missing_tables_keep_the_server_from_starting()
    {
        var problems = ReadinessCheck.Run(new ReadinessContext(CompleteConfig(), _gameData.Path));

        var tables = Assert.Single(problems, problem => problem.Level == ReadinessLevel.Fatal);
        Assert.Contains("tables missing", tables.Problem);
        Assert.False(ReadinessReport.CanStart(problems));
        Assert.Contains("CANNOT START", ReadinessReport.Lines(problems)[0]);
    }

    [Fact]
    public void An_incomplete_table_set_names_the_missing_tables()
    {
        _gameData.Write("tables/STAGE.csv", "\"StageID\"\n");
        _gameData.Write("navmesh/NAVIMESH_1.bin", "x");

        var problems = ReadinessCheck.Run(new ReadinessContext(CompleteConfig(), _gameData.Path));

        var tables = Assert.Single(problems);
        Assert.Equal(ReadinessLevel.Fatal, tables.Level);
        Assert.Contains("CLASS_CREATE.csv, STRING_BUILTIN.csv", tables.Problem);
    }

    [Fact]
    public void A_missing_navmesh_is_only_a_notice()
    {
        WriteGameData();
        Directory.Delete(_gameData.Combine("navmesh"), recursive: true);

        var problems = ReadinessCheck.Run(new ReadinessContext(CompleteConfig(), _gameData.Path));

        var navmesh = Assert.Single(problems);
        Assert.Equal(ReadinessLevel.Notice, navmesh.Level);
        Assert.Contains("navmesh", navmesh.Problem);
        Assert.True(ReadinessReport.IsReady(problems));
    }

    [Fact]
    public void Each_missing_client_setting_is_reported_with_its_fix()
    {
        WriteGameData();
        var config = CompleteConfig();
        config.ClientVersions = [];
        config.BootstrapFieldPrefix = "";
        config.PatchSubPath = "";

        var problems = ReadinessCheck.Run(new ReadinessContext(config, _gameData.Path));

        Assert.Equal(3, problems.Count);
        Assert.All(problems, problem => Assert.Equal(ReadinessLevel.Error, problem.Level));
        Assert.Contains(problems, problem => problem.Problem.Contains("ClientVersions") && problem.Fix.Contains("setup --client"));
        Assert.Contains(problems, problem => problem.Problem.Contains("BootstrapFieldPrefix"));
        Assert.Contains(problems, problem => problem.Problem.Contains("PatchRootUrl / PatchSubPath"));
        Assert.False(ReadinessReport.IsReady(problems));
        Assert.True(ReadinessReport.CanStart(problems));
    }

    [Fact]
    public void Example_placeholders_count_as_not_set()
    {
        WriteGameData();
        var config = CompleteConfig();
        config.ClientVersions = ["<major>.<minor>.<patch>"];
        config.BootstrapFieldPrefix = "<field prefix>";
        config.PublicHost = "<address players connect to>";

        var problems = ReadinessCheck.Run(new ReadinessContext(config, _gameData.Path));

        Assert.Equal(3, problems.Count);
        Assert.All(problems, problem => Assert.Equal(ReadinessLevel.Error, problem.Level));
        Assert.Contains(problems, problem => problem.Problem.Contains("PublicHost is not set"));
    }

    [Fact]
    public void A_loopback_public_host_is_a_notice()
    {
        WriteGameData();
        var config = CompleteConfig();
        config.PublicHost = "127.0.0.1";

        var notice = Assert.Single(ReadinessCheck.Run(new ReadinessContext(config, _gameData.Path)));

        Assert.Equal(ReadinessLevel.Notice, notice.Level);
        Assert.Contains("PublicHost", notice.Problem);
    }

    [Fact]
    public void An_enabled_updater_needs_its_bootstrap_url_and_a_valid_pak_key()
    {
        WriteGameData();
        var config = CompleteConfig();
        config.Updater = new UpdaterSettings { Enabled = true, PakAesKey = "not-hex" };

        var problems = ReadinessCheck.Run(new ReadinessContext(config, _gameData.Path));

        Assert.Equal(2, problems.Count);
        Assert.Contains(problems, problem => problem.Problem.Contains("EnvUrl"));
        Assert.Contains(problems, problem => problem.Problem.Contains("not 64 hex characters"));
    }

    [Fact]
    public void A_pak_key_file_that_does_not_exist_is_reported()
    {
        WriteGameData();
        var config = CompleteConfig();
        config.Updater = new UpdaterSettings
        {
            Enabled = true,
            EnvUrl = "https://bootstrap.test/env.json",
            PakAesKeyFile = _gameData.Combine("no-such-key"),
        };

        var problem = Assert.Single(ReadinessCheck.Run(new ReadinessContext(config, _gameData.Path)));

        Assert.Contains("does not exist", problem.Problem);
    }

    [Fact]
    public void A_complete_updater_setup_is_not_reported()
    {
        WriteGameData();
        var config = CompleteConfig();
        config.Updater = new UpdaterSettings
        {
            Enabled = true,
            EnvUrl = "https://bootstrap.test/env.json",
            PakAesKeyFile = _gameData.Write("pak_key", "0x" + new string('a', 64) + "\n"),
        };

        Assert.Empty(ReadinessCheck.Run(new ReadinessContext(config, _gameData.Path)));
    }

    [Fact]
    public void An_admin_panel_without_an_account_is_a_notice_and_unknown_is_not_reported()
    {
        WriteGameData();
        var config = CompleteConfig();
        config.Admin.Enabled = true;

        var notice = Assert.Single(ReadinessCheck.Run(new ReadinessContext(config, _gameData.Path, HasAdminAccount: false)));
        Assert.Equal(ReadinessLevel.Notice, notice.Level);
        Assert.Contains("no admin account", notice.Problem);

        Assert.Empty(ReadinessCheck.Run(new ReadinessContext(config, _gameData.Path, HasAdminAccount: null)));
    }

    [Fact]
    public void The_report_lists_every_problem_with_its_fix_most_serious_first()
    {
        var config = CompleteConfig();
        config.ClientVersions = [];

        var problems = ReadinessCheck.Run(new ReadinessContext(config, _gameData.Path));
        var lines = ReadinessReport.Lines(problems);

        Assert.Equal(1 + 2 * problems.Count, lines.Count);
        Assert.StartsWith("  [fatal]", lines[1]);
        Assert.StartsWith("      fix: ", lines[2]);
        Assert.StartsWith("  [error]", lines[3]);
        Assert.StartsWith("  [notice]", lines[^2]);
    }

  [Fact]
  public void Invalid_or_duplicate_listener_ports_are_fatal()
  {
      WriteGameData();
      var config = CompleteConfig();
      config.HttpPort = 0;
      config.FrontPort = 7000;
      config.GatewayPort = 7000;

      var problems = ReadinessCheck.Run(new ReadinessContext(config, _gameData.Path));

      Assert.Equal(2, problems.Count);
      Assert.All(problems, problem => Assert.Equal(ReadinessLevel.Fatal, problem.Level));
      Assert.Contains(problems, problem => problem.Problem.Contains("HttpPort=0"));
      Assert.Contains(problems, problem => problem.Problem.Contains("FrontPort and GatewayPort both use 7000"));
      Assert.False(ReadinessReport.CanStart(problems));
  }

  [Fact]
  public void Malformed_packet_key_hex_is_fatal()
  {
      WriteGameData();
      var config = CompleteConfig();
      config.PacketKeyHex = "not-a-32-char-hex-key";

      var problem = Assert.Single(ReadinessCheck.Run(new ReadinessContext(config, _gameData.Path)));

      Assert.Equal(ReadinessLevel.Fatal, problem.Level);
      Assert.Contains("PacketKeyHex", problem.Problem);
      Assert.False(ReadinessReport.CanStart([problem]));
  }

  [Fact]
  public void Valid_32_char_packet_key_hex_passes()
  {
      WriteGameData();
      var config = CompleteConfig();
      config.PacketKeyHex = "  0123456789abcdef0123456789ABCDEF  ";

      Assert.Empty(ReadinessCheck.Run(new ReadinessContext(config, _gameData.Path)));
  }

    private static ServerConfig CompleteConfig()
    {
        return new ServerConfig
        {
            PublicHost = "203.0.113.10",
            ClientVersions = ["1.2.3"],
            BootstrapFieldPrefix = "Test",
            PatchRootUrl = "https://cdn.test/",
            PatchSubPath = "resource/1/abc/",
        };
    }

    private void WriteGameData()
    {
        foreach (var table in ReadinessCheck.RequiredTables)
        {
            _gameData.Write($"tables/{table}.csv", "\"Id\"\n");
        }

        _gameData.Write("navmesh/NAVIMESH_1.bin", "x");
    }
}
