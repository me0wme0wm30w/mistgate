using System.Text.Json.Nodes;
using Mistgate.Server.Setup;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Setup;

/// <summary>appsettings.local.json edits: new files start empty, existing values stay, example placeholders are dropped.</summary>
public sealed class LocalSettingsFileTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void A_missing_file_is_created_with_only_the_set_values()
    {
        var path = _folder.Combine("appsettings.local.json");

        var file = LocalSettingsFile.Load(path);
        file.SetClientVersion("1.2.3");
        file.Save();

        Assert.False(file.Existed);
        var root = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        Assert.Equal("""{"Mistgate":{"ClientVersions":["1.2.3"]}}""", root.ToJsonString());
    }

    [Fact]
    public void Existing_values_stay_and_the_new_version_goes_first()
    {
        var path = _folder.Write("appsettings.local.json", """
            {
              // operator notes
              "Mistgate": {
                "BootstrapFieldPrefix": "Test",
                "ClientVersions": [ "1.2.2", "<major>.<minor>.<patch>", "1.2.3" ],
                "Admin": { "Enabled": true },
              },
              "Logging": { "LogLevel": { "Default": "Debug" } }
            }
            """);

        var file = LocalSettingsFile.Load(path);
        file.SetClientVersion("1.2.3");
        file.SetString("PublicHost", "203.0.113.10");
        file.Save();

        Assert.True(file.Existed);
        var mistgate = JsonNode.Parse(File.ReadAllText(path))!["Mistgate"]!;
        Assert.Equal("""["1.2.3","1.2.2"]""", mistgate["ClientVersions"]!.ToJsonString());
        Assert.Equal("Test", mistgate["BootstrapFieldPrefix"]!.GetValue<string>());
        Assert.Equal("203.0.113.10", mistgate["PublicHost"]!.GetValue<string>());
        Assert.True(mistgate["Admin"]!["Enabled"]!.GetValue<bool>());
        Assert.Equal("Debug", JsonNode.Parse(File.ReadAllText(path))!["Logging"]!["LogLevel"]!["Default"]!.GetValue<string>());
    }

    [Fact]
    public void A_file_that_is_not_a_json_object_is_refused()
    {
        var path = _folder.Write("appsettings.local.json", "[1, 2]");

        Assert.Throws<InvalidDataException>(() => LocalSettingsFile.Load(path));
    }
}
