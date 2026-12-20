using System.Collections.Concurrent;

namespace Mistgate.Game.Duel;

/// <summary>
/// Pending duel requests (requester -> target, 30 s) and running duels (both sides map to their <see cref="RunningDuel"/>).
/// Restart: transient; running duels and requests end as on a disconnect.
/// </summary>
public sealed class DuelRegistry
{
    public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    private readonly ConcurrentDictionary<long, (long Target, DateTime At)> _requests = new();
    private readonly ConcurrentDictionary<long, RunningDuel> _duels = new();
    private readonly Lock _startLock = new();
    private long _nextFlag = 1;

    public bool InDuel(long characterId) => _duels.ContainsKey(characterId);

    public RunningDuel? Find(long characterId) => _duels.GetValueOrDefault(characterId);

    public long? Opponent(long characterId) => Find(characterId)?.OpponentOf(characterId);

    /// <summary>When the running duel of <paramref name="characterId"/> runs out of time (null when not dueling).</summary>
    public DateTime? EndsAt(long characterId) => Find(characterId)?.EndsAt;

    /// <summary>Every running duel once.</summary>
    public IReadOnlyList<RunningDuel> Running => _duels.Values.Distinct().ToList();

    public bool HasPendingRequest(long requesterId)
    {
        return _requests.TryGetValue(requesterId, out var request) && DateTime.UtcNow - request.At < RequestTimeout;
    }

    public void Request(long requesterId, long targetId) => _requests[requesterId] = (targetId, DateTime.UtcNow);

    /// <summary>
    /// Consume a request from <paramref name="requesterId"/> to <paramref name="targetId"/>; false if none / expired.
    /// </summary>
    public bool TakeRequest(long requesterId, long targetId)
    {
        if (!_requests.TryGetValue(requesterId, out var request))
        {
            return false;
        }

        var pending = request.Target == targetId && DateTime.UtcNow - request.At < RequestTimeout;

        return pending && _requests.TryRemove(requesterId, out _);
    }

    /// <summary>A uid for a duel flag that is not a planted object.</summary>
    public long NextFlagUid() => Interlocked.Increment(ref _nextFlag);

    /// <summary>Start <paramref name="duel"/> for both its sides; false (nothing started) when either side already duels.</summary>
    public bool Start(RunningDuel duel)
    {
        lock (_startLock)
        {
            if (InDuel(duel.FirstId) || InDuel(duel.SecondId))
            {
                return false;
            }

            _duels[duel.FirstId] = duel;
            _duels[duel.SecondId] = duel;

            return true;
        }
    }

    /// <summary>
    /// Start a duel without ring or countdown that runs until <paramref name="endsAt"/>; returns its flag uid, or null
    /// when either side already duels.
    /// </summary>
    public long? Start(long firstId, long secondId, DateTime endsAt)
    {
        var duel = new RunningDuel
        {
            FirstId = firstId,
            SecondId = secondId,
            FlagUid = NextFlagUid(),
            StartsAt = DateTime.UtcNow,
            EndsAt = endsAt,
        };
        return Start(duel) ? duel.FlagUid : null;
    }

    /// <summary>One participant of every duel whose time is up at <paramref name="now"/>.</summary>
    public IReadOnlyList<long> Expired(DateTime now)
    {
        return Running
            .Where(duel => duel.EndsAt <= now)
            .Select(duel => duel.FirstId)
            .ToList();
    }

    /// <summary>
    /// End the duel of <paramref name="characterId"/>; returns it, or null when not dueling.
    /// </summary>
    public RunningDuel? End(long characterId)
    {
        if (!_duels.TryRemove(characterId, out var duel))
        {
            return null;
        }

        _duels.TryRemove(duel.OpponentOf(characterId), out _);

        return duel;
    }
}
