using System.Text.Json;

namespace Mistgate.Game.Runtime;

/// <summary>
/// Typed snapshot of a piece of live game state: <see cref="Capture"/> takes a self-contained copy, <see cref="RestoreAsync"/>
/// puts it back after a restart and re-checks everything time-based against the clock (what expired while the server
/// was down is dropped, not restored).
/// </summary>
public interface ISnapshotState<TSnapshot> : IRuntimeState
    where TSnapshot : class
{
    TSnapshot Capture();

    Task RestoreAsync(TSnapshot snapshot);

    string IRuntimeState.CaptureJson() => JsonSerializer.Serialize(Capture(), RuntimeStateJson.Options);

    Task IRuntimeState.RestoreJsonAsync(string json)
    {
        var snapshot = JsonSerializer.Deserialize<TSnapshot>(json, RuntimeStateJson.Options);

        return snapshot is null ? Task.CompletedTask : RestoreAsync(snapshot);
    }
}
