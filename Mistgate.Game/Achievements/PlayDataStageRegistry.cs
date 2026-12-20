using System.Collections.Concurrent;

namespace Mistgate.Game.Achievements;

/// <summary>
/// The stage each character last counted as entered while it stays in the game: loading the same stage again (a reload)
/// is no new entry for the stage entry play-data counters. Leaving the game forgets it.
/// </summary>
public sealed class PlayDataStageRegistry
{
    private readonly ConcurrentDictionary<long, int> _lastStage = new();

    /// <summary>True when <paramref name="stageId"/> differs from the stage the character was last counted in.</summary>
    public bool Enter(long characterId, int stageId)
    {
        var previous = _lastStage.GetValueOrDefault(characterId);
        _lastStage[characterId] = stageId;

        return previous != stageId;
    }

    /// <summary>The character left the game.</summary>
    public void Leave(long characterId) => _lastStage.TryRemove(characterId, out _);
}
