using Microsoft.Extensions.Logging;
using Mistgate.Config;
using Mistgate.Domain.Runtime;
using Mistgate.Game.Cluster;

namespace Mistgate.Game.Runtime;

/// <summary>
/// Saves and restores every piece of live game state that must survive a restart (<see cref="IRuntimeState"/>) and
/// writes out the in-memory progress kept between character saves (<see cref="IRuntimeCheckpoint"/>). The host saves
/// on a graceful stop and every <see cref="RuntimeStateSettings.CheckpointSeconds"/>, and restores once at boot before
/// the game ports open. Snapshots older than <see cref="RuntimeStateSettings.SnapshotMaxAgeMinutes"/> or of another
/// layout version are ignored. In a cluster each node keeps its own snapshots (keys prefixed with its node id), so a
/// node restarted with the same id gets its state back.
/// </summary>
public sealed class RuntimeStateRegistry(
    IEnumerable<IRuntimeState> states,
    IEnumerable<IRuntimeCheckpoint> checkpoints,
    IRuntimeStateStore store,
    ServerConfig config,
    ClusterTopologyRegistry topology,
    ILogger<RuntimeStateRegistry> log)
{
    private readonly SemaphoreSlim _saving = new(1, 1);

    public TimeSpan MaxAge => TimeSpan.FromMinutes(Math.Max(1, config.RuntimeState.SnapshotMaxAgeMinutes));

    private string KeyPrefix => topology.Clustered ? $"node:{topology.NodeId}/" : "";

    /// <summary>Write the checkpoints, then save a snapshot of every state. Returns how many states were saved.</summary>
    public async Task<int> SaveAllAsync(DateTime utcNow)
    {
        await _saving.WaitAsync();

        try
        {
            await CheckpointAllAsync();

            var records = states
                .Select(state => Capture(state, utcNow))
                .OfType<RuntimeStateRecord>()
                .ToList();

            await store.SaveAsync(records);

            return records.Count;
        }
        finally
        {
            _saving.Release();
        }
    }

    /// <summary>Put every saved state back (boot). Returns how many states were restored.</summary>
    public async Task<int> RestoreAllAsync(DateTime utcNow)
    {
        var saved = (await store.LoadAsync(KeyPrefix)).ToDictionary(record => record.Key);
        var restored = 0;

        foreach (var state in states.OrderBy(state => state.RestoreOrder))
        {
            if (!saved.TryGetValue(KeyPrefix + state.StateKey, out var record) || !IsUsable(state, record, utcNow))
            {
                continue;
            }

            try
            {
                await state.RestoreJsonAsync(record.Payload);
                restored++;
            }
            catch (Exception exception)
            {
                log.LogWarning(exception, "runtime state: {Key} could not be restored", state.StateKey);
            }
        }

        log.LogInformation("runtime state: {Restored} of {Count} states restored", restored, states.Count());

        return restored;
    }

    private async Task CheckpointAllAsync()
    {
        foreach (var checkpoint in checkpoints)
        {
            try
            {
                await checkpoint.CheckpointAsync();
            }
            catch (Exception exception)
            {
                log.LogWarning(exception, "runtime state: checkpoint of {Type} failed", checkpoint.GetType().Name);
            }
        }
    }

    private RuntimeStateRecord? Capture(IRuntimeState state, DateTime utcNow)
    {
        try
        {
            return new RuntimeStateRecord
            {
                Key = KeyPrefix + state.StateKey,
                Version = state.StateVersion,
                Payload = state.CaptureJson(),
                SavedAt = utcNow,
            };
        }
        catch (Exception exception)
        {
            log.LogWarning(exception, "runtime state: {Key} could not be saved", state.StateKey);

            return null;
        }
    }

    private bool IsUsable(IRuntimeState state, RuntimeStateRecord record, DateTime utcNow)
    {
        if (record.Version != state.StateVersion)
        {
            log.LogInformation(
                "runtime state: {Key} ignored (saved as version {Saved}, now {Current})",
                state.StateKey,
                record.Version,
                state.StateVersion);

            return false;
        }

        var age = utcNow - DateTime.SpecifyKind(record.SavedAt, DateTimeKind.Utc);
        if (age > MaxAge)
        {
            log.LogInformation("runtime state: {Key} discarded, saved {Minutes:0} minutes ago", state.StateKey, age.TotalMinutes);

            return false;
        }

        return true;
    }
}
