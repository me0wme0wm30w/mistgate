using System.Collections.Concurrent;

namespace Mistgate.Game.Matching;

/// <summary>
/// Dungeon auto-matching queue: who waits for which dungeon, in arrival order.
/// Restart: transient; waiting players join the queue again.
/// </summary>
public sealed class MatchingRegistry
{
    private readonly ConcurrentDictionary<long, (uint Dungeon, DateTime Since)> _queue = new();

    /// <summary>Queue (or re-queue) a character for a dungeon; dungeon 0 leaves the queue.</summary>
    public void Enqueue(long characterId, uint dungeonIndex)
    {
        if (dungeonIndex == 0)
        {
            _queue.TryRemove(characterId, out _);
        }
        else
        {
            _queue[characterId] = (dungeonIndex, DateTime.UtcNow);
        }
    }

    public bool Dequeue(long characterId) => _queue.TryRemove(characterId, out _);

    public uint? QueuedFor(long characterId) => _queue.TryGetValue(characterId, out var entry) ? entry.Dungeon : null;

    /// <summary>Characters waiting for a dungeon, oldest first.</summary>
    public IReadOnlyList<long> Waiting(uint dungeonIndex)
    {
        return _queue
            .Where(entry => entry.Value.Dungeon == dungeonIndex)
            .OrderBy(entry => entry.Value.Since)
            .Select(entry => entry.Key)
            .ToList();
    }
}
