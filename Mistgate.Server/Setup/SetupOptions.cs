namespace Mistgate.Server.Setup;

/// <summary>
/// What the setup command works on: the client install folder, the address clients connect to (null = keep the configured
/// one; the client is then pointed at 127.0.0.1), whether to point the client at this server, the pak key (as hex or as a
/// file holding it; either one turns the updater on and harvests the game data), the official bootstrap document URL when the
/// client cannot tell it (null = read from the client), the folder of the settings files, the
/// GameData folder the server reads, and extra --Mistgate:Key=value settings.
/// </summary>
public sealed record SetupOptions(
    string ClientDir,
    string? Host,
    bool PointClient,
    string? PakKey,
    string? PakKeyFile,
    string? EnvUrl,
    string ContentRoot,
    string GameDataDir,
    IReadOnlyList<string> Overrides)
{
    /// <summary>A pak key was given: set up the updater and harvest the game data.</summary>
    public bool Harvest => PakKey is not null || PakKeyFile is not null;
}
