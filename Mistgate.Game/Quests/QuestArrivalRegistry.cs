using System.Collections.Concurrent;

namespace Mistgate.Game.Quests;

/// <summary>
/// In-memory index of every online character's active position missions (MoveTo / ArrivePos*), so movement packets can
/// detect arrival without a database query. Rebuilt by QuestService whenever a character's quest progress changes.
/// Restart: transient; rebuilt from the saved quests when the character enters the world.
/// </summary>
public sealed class QuestArrivalRegistry
{
    private readonly ConcurrentDictionary<long, IReadOnlyList<QuestArrivalTarget>> _targets = new();

    public void Set(long characterId, IReadOnlyList<QuestArrivalTarget> targets)
    {
        if (targets.Count == 0)
        {
            _targets.TryRemove(characterId, out _);
        }
        else
        {
            _targets[characterId] = targets;
        }
    }

    public void Forget(long characterId) => _targets.TryRemove(characterId, out _);

    /// <summary>
    /// Targets the position (x, y) is inside of (2D distance); they are removed so one arrival counts once.
    /// <paramref name="stageId"/> (0 = unknown) must match a target's stage when both are known.
    /// </summary>
    public IReadOnlyList<QuestArrivalTarget> TakeHits(long characterId, float x, float y, int stageId = 0)
    {
        if (!_targets.TryGetValue(characterId, out var targets))
        {
            return [];
        }

        var hits = targets.Where(target => IsOnStage(target, stageId) && IsInside(target, x, y)).ToList();
        if (hits.Count > 0)
        {
            Set(characterId, targets.Except(hits).ToList());
        }

        return hits;
    }

    private static bool IsOnStage(QuestArrivalTarget target, int stageId)
    {
        return stageId == 0 || target.StageId == 0 || target.StageId == stageId;
    }

    private static bool IsInside(QuestArrivalTarget target, float x, float y)
    {
        var dx = target.X - x;
        var dy = target.Y - y;

        return dx * dx + dy * dy <= target.Radius * target.Radius;
    }
}
