using System.Collections.Concurrent;
using Mistgate.Game.Stats;

namespace Mistgate.Game.Combat.Passives;

/// <summary>
/// Firing of triggered passives: a passive whose condition holds rolls its ConditionPer % chance and, when it fires, starts
/// its CoolTime (per character and passive). A passive still cooling down neither rolls nor fires.
/// Restart: transient; passive cooldowns start fresh, as after a relog.
/// </summary>
public sealed class PassiveTriggerRegistry
{
    private readonly ConcurrentDictionary<(long CharacterId, int PassiveId), DateTime> _readyAt = new();

    /// <summary>The passives of <paramref name="candidates"/> that match, are ready and pass their chance roll now.</summary>
    public List<ConditionalPassive> Fire(
        long characterId,
        IEnumerable<ConditionalPassive> candidates,
        Func<ConditionalPassive, bool> matches,
        DateTime now,
        Random random)
    {
        var fired = new List<ConditionalPassive>();

        foreach (var passive in candidates.DistinctBy(passive => passive.PassiveId))
        {
            var key = (characterId, passive.PassiveId);
            if (_readyAt.TryGetValue(key, out var ready) && now < ready)
            {
                continue;
            }

            if (!matches(passive) || !PassiveProcs.RollChance(passive, random))
            {
                continue;
            }

            _readyAt[key] = now.AddSeconds(Math.Max(0, passive.CoolTimeSeconds));
            fired.Add(passive);
        }

        return fired;
    }
}
