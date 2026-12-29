namespace Mistgate.Server.Tests.Setup;

/// <summary>The build settings file of a client installed as &lt;install&gt;/Client/Game, as the setup tests write it.</summary>
public static class TestClientInstall
{
    public const string SettingsPath = "Client/Game/Content/additional/buildversion.ini";

    public const string OfficialUrl = "https://bootstrap.test/env/WIN/env.json";

    /// <summary>A build settings file with mixed line endings and a quoted URL, like an installed client's.</summary>
    public static string Settings(string version = "1.2.3")
    {
        var parts = version.Split('.');

        return "[/Script/Game.BuildVersion]\r\n"
            + "BuildName=TestBuild\n"
            + "BuildRevision=1\r\n"
            + $"ServerInfoURL=\"{OfficialUrl}\"\n"
            + $"MajorVersion={parts[0]}\n"
            + $"MinorVersion={parts[1]}\n"
            + $"PatchVersion={parts[2]}\n"
            + "\r\n";
    }
}
