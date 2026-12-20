using Mistgate.Game.Objects;
using Mistgate.Protocol;

namespace Mistgate.Game.Duel;

/// <summary>
/// One running duel: its two sides, its flag (object and uid), the ring centre, when blows start counting and when its
/// time is up, and since when each side stands out of the ring.
/// </summary>
public sealed class RunningDuel
{
    private readonly Dictionary<long, DateTime> _outSince = [];

    public required long FirstId { get; init; }

    public required long SecondId { get; init; }

    public long FlagUid { get; set; }

    /// <summary>The planted flag object, removed when the duel ends; null when none was planted.</summary>
    public WorldObject? Flag { get; set; }

    /// <summary>Centre of the ring; null = no ring is enforced.</summary>
    public _vector3? Center { get; init; }

    public DateTime StartsAt { get; init; }

    public DateTime EndsAt { get; init; }

    public IReadOnlyList<long> Sides => [FirstId, SecondId];

    public long OpponentOf(long characterId) => characterId == FirstId ? SecondId : FirstId;

    /// <summary>The countdown is over: blows between the sides count.</summary>
    public bool Fighting(DateTime now) => now >= StartsAt;

    public DateTime? OutSince(long characterId)
    {
        lock (_outSince)
        {
            return _outSince.TryGetValue(characterId, out var since) ? since : null;
        }
    }

    public void MarkOut(long characterId, DateTime now)
    {
        lock (_outSince)
        {
            _outSince[characterId] = now;
        }
    }

    public void MarkBack(long characterId)
    {
        lock (_outSince)
        {
            _outSince.Remove(characterId);
        }
    }
}
