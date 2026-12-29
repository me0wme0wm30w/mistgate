namespace Mistgate.Server.Setup;

/// <summary>
/// What the setup command works on: the client install folder, the address clients connect to (null = keep the configured
/// one; the client is then pointed at 127.0.0.1), whether to point the client at this server, the folder of the settings
/// files, the GameData folder the server reads, and extra --Mistgate:Key=value settings.
/// </summary>
public sealed record SetupOptions(
    string ClientDir,
    string? Host,
    bool PointClient,
    string ContentRoot,
    string GameDataDir,
    IReadOnlyList<string> Overrides);
