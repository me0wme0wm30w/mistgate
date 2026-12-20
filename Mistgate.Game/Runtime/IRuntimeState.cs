namespace Mistgate.Game.Runtime;

/// <summary>
/// Live game state that survives a restart: saved under <see cref="StateKey"/> on a graceful stop and by the periodic
/// checkpoint (<see cref="RuntimeStateRegistry"/>), read back at boot before players can connect. Implement
/// <see cref="ISnapshotState{TSnapshot}"/>, which provides the JSON members.
/// </summary>
public interface IRuntimeState
{
    /// <summary>Unique, stable name of the state (e.g. "bosses.world").</summary>
    string StateKey { get; }

    /// <summary>Layout version of the snapshot; a saved snapshot of another version is ignored at boot.</summary>
    int StateVersion => 1;

    /// <summary>Restore order at boot, lowest first (state that others place things into restores first).</summary>
    int RestoreOrder => 0;

    /// <summary>The current state as JSON.</summary>
    string CaptureJson();

    /// <summary>Put a saved state back (at boot, before players connect).</summary>
    Task RestoreJsonAsync(string json);
}
