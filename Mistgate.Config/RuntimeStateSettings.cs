namespace Mistgate.Config;

/// <summary>
/// Restarts without loss (ServerConfig.RuntimeState, config section Mistgate:RuntimeState). Live game state that is not
/// kept in the character tables (world boss appearances, battles in progress, instances, drops on the ground...) is
/// saved as snapshots on a graceful stop and every <see cref="CheckpointSeconds"/>, and read back at boot. A stop first
/// drains the server: no new logins or battle / dungeon entries, a notice to everyone online, up to
/// <see cref="DrainGraceSeconds"/> for players to leave, then the last snapshot and the character saves.
/// </summary>
public sealed class RuntimeStateSettings
{
    /// <summary>Snapshots older than this are ignored at boot (the state they describe is out of date).</summary>
    public int SnapshotMaxAgeMinutes { get; set; } = 30;

    /// <summary>Seconds between periodic snapshots (what a crash can lose at most). 0 = only on a graceful stop.</summary>
    public int CheckpointSeconds { get; set; } = 60;

    /// <summary>Seconds a graceful stop waits for online players to leave before it saves and disconnects them.</summary>
    public int DrainGraceSeconds { get; set; } = 30;

    /// <summary>Notice shown to everyone online when a graceful stop begins. Empty = no notice.</summary>
    public string DrainNotice { get; set; } =
        "The server is restarting for maintenance. Your progress is saved; please log in again in a few minutes.";

    /// <summary>
    /// Seconds a dungeon instance restored at boot waits for its members to come back before it closes (an instance
    /// nobody is in normally closes after one minute).
    /// </summary>
    public int RestoredInstanceGraceSeconds { get; set; } = 600;
}
