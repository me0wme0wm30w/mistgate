namespace Mistgate.Game.Runtime;

/// <summary>
/// State kept in memory between writes to the character tables (e.g. a running exp booster): written out by every
/// periodic checkpoint and on a graceful stop (<see cref="RuntimeStateRegistry"/>), so a restart loses nothing.
/// </summary>
public interface IRuntimeCheckpoint
{
    Task CheckpointAsync();
}
