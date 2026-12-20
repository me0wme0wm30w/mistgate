using System.Collections.Concurrent;
using Mistgate.Config;
using Mistgate.Game.Runtime;

namespace Mistgate.Game.PlayerKill;

/// <summary>
/// Aggressor marks (pink name): a player who attacks an innocent player is marked for ServerConfig.PkAggressorSeconds,
/// renewed by every further aggression. While marked, anyone in a mode that attacks aggressors may hit it freely. The
/// registry also remembers whom each aggressor attacked, so a kill of that victim within the mark costs alignment points.
/// Restart: snapshot; running marks and aggressions come back with their original end, expired ones are dropped.
/// </summary>
public sealed class PkAggressorRegistry(ServerConfig config) : ISnapshotState<PkAggressorSnapshot>
{
    private readonly ConcurrentDictionary<long, DateTime> _until = new();
    private readonly ConcurrentDictionary<(long Attacker, long Victim), DateTime> _aggressions = new();

    public string StateKey => "pk.aggressors";

    public TimeSpan Duration => TimeSpan.FromSeconds(Math.Max(1, config.PkAggressorSeconds));

    public bool IsAggressor(long characterId, DateTime now) =>
        _until.TryGetValue(characterId, out var until) && now < until;

    /// <summary>End of the mark, or null when the player is not marked.</summary>
    public DateTime? Until(long characterId, DateTime now) =>
        _until.TryGetValue(characterId, out var until) && now < until ? until : null;

    /// <summary>Whether <paramref name="attackerId"/> attacked <paramref name="victimId"/> as an aggressor within the mark.</summary>
    public bool Aggressed(long attackerId, long victimId, DateTime now) =>
        _aggressions.TryGetValue((attackerId, victimId), out var until) && now < until;

    /// <summary>Mark (or renew) the aggressor for an attack on <paramref name="victimId"/>; returns when the mark ends.</summary>
    public DateTime Mark(long attackerId, long victimId, DateTime now)
    {
        var until = now + Duration;
        _until[attackerId] = until;
        _aggressions[(attackerId, victimId)] = until;

        return until;
    }

    /// <summary>Forget an aggression once its kill has been counted.</summary>
    public void Settle(long attackerId, long victimId) => _aggressions.TryRemove((attackerId, victimId), out _);

    public PkAggressorSnapshot Capture()
    {
        var marks = _until.Select(mark => (mark.Key, mark.Value)).ToList();
        var aggressions = _aggressions
            .Select(aggression => (aggression.Key.Attacker, aggression.Key.Victim, aggression.Value))
            .ToList();

        return new PkAggressorSnapshot(marks, aggressions);
    }

    public Task RestoreAsync(PkAggressorSnapshot snapshot)
    {
        var now = DateTime.UtcNow;

        foreach (var (characterId, until) in snapshot.Marks.Where(mark => mark.Until > now))
        {
            _until[characterId] = until;
        }

        foreach (var (attacker, victim, until) in snapshot.Aggressions.Where(aggression => aggression.Until > now))
        {
            _aggressions[(attacker, victim)] = until;
        }

        return Task.CompletedTask;
    }
}
