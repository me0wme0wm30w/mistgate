using System.Collections.Concurrent;
using Mistgate.Game.Runtime;

namespace Mistgate.Game.Bosses;

/// <summary>
/// Final rankings of killed world / event bosses, one per zone (the latest kill there). The live ranking of a boss still
/// alive is read from the boss itself; a result is dropped once it expires (the event window ended) or when the zone's
/// next boss kill replaces it.
/// Restart: snapshot; results still in their window stay viewable, expired ones are dropped.
/// </summary>
public sealed class BossContributionRegistry : ISnapshotState<List<BossFightResult>>
{
    private readonly ConcurrentDictionary<long, BossFightResult> _results = new();

    public string StateKey => "bosses.contribution-results";

    public void Record(BossFightResult result)
    {
        Prune(DateTime.UtcNow);
        _results[result.ZoneUid] = result;
    }

    public BossFightResult? Find(long zoneUid, DateTime now)
    {
        if (!_results.TryGetValue(zoneUid, out var result))
        {
            return null;
        }

        if (result.ExpiresAt > now)
        {
            return result;
        }

        _results.TryRemove(new KeyValuePair<long, BossFightResult>(zoneUid, result));

        return null;
    }

    /// <summary>Drops every result whose window has ended.</summary>
    public void Prune(DateTime now)
    {
        foreach (var (zoneUid, result) in _results.Where(entry => entry.Value.ExpiresAt <= now))
        {
            _results.TryRemove(new KeyValuePair<long, BossFightResult>(zoneUid, result));
        }
    }

    public List<BossFightResult> Capture() => _results.Values.ToList();

    public Task RestoreAsync(List<BossFightResult> snapshot)
    {
        var now = DateTime.UtcNow;

        foreach (var result in snapshot.Where(result => result.ExpiresAt > now))
        {
            _results[result.ZoneUid] = result;
        }

        return Task.CompletedTask;
    }
}
