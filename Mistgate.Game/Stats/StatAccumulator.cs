namespace Mistgate.Game.Stats;

/// <summary>
/// Working state of one stat computation: raw Add/Ratio sums per STATUS id, combat point that does not come from stats
/// (skills, pet skills, magic orb levels...), and the skill passives (SKILL_PASSIVE id -> level) granted by any source.
/// When <see cref="BySource"/> is set, every Add is also recorded under the current <see cref="Source"/> (a
/// <see cref="StatSourceId"/>, 0 = unattributed) and every passive remembers the source of its winning grant; the stat
/// detail popup (STAT_CONTENTS_LIST) reads that split.
/// </summary>
public sealed class StatAccumulator
{
    public Dictionary<int, long> Raw { get; } = [];
    public Dictionary<int, int> Passives { get; } = [];
    public long BonusCombatPoint { get; set; }

    /// <summary>Stat source of the following Add/AddPassive calls (<see cref="StatSourceId"/>; 0 = unattributed).</summary>
    public int Source { get; set; }

    /// <summary>(source, STATUS id) -> raw sum; null = no per-source tracking (the normal stat computation).</summary>
    public Dictionary<(int Source, int StatusId), long>? BySource { get; init; }

    /// <summary>SKILL_PASSIVE id -> source of the grant that set its level (tracked with <see cref="BySource"/>).</summary>
    public Dictionary<int, int> PassiveSources { get; } = [];

    public void Add(int type, long value)
    {
        if (type <= 0 || value == 0)
        {
            return;
        }

        Raw[type] = Raw.GetValueOrDefault(type) + value;

        if (BySource is not null)
        {
            BySource[(Source, type)] = BySource.GetValueOrDefault((Source, type)) + value;
        }
    }

    public void Add(IEnumerable<(int Type, long Value)> values)
    {
        foreach (var (type, value) in values)
        {
            Add(type, value);
        }
    }

    /// <summary>Grant a passive; the highest level wins when several sources grant the same one.</summary>
    public void AddPassive(int passiveId, int level)
    {
        if (passiveId <= 0)
        {
            return;
        }

        int grantedLevel = Math.Max(1, level);
        int currentLevel = Passives.GetValueOrDefault(passiveId);

        if (BySource is not null && grantedLevel > currentLevel)
        {
            PassiveSources[passiveId] = Source;
        }

        Passives[passiveId] = Math.Max(currentLevel, grantedLevel);
    }
}
