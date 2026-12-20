namespace Mistgate.Domain.Runtime;

/// <summary>
/// One saved piece of live game state (a snapshot written on a graceful stop and by the periodic checkpoint, read back
/// at boot): its key, the version of its layout, the state as JSON and when it was saved (UTC).
/// </summary>
public sealed class RuntimeStateRecord
{
    public string Key { get; set; } = "";

    public int Version { get; set; }

    public string Payload { get; set; } = "";

    public DateTime SavedAt { get; set; }
}
