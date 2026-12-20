using Mistgate.Game.Rewards;
using Mistgate.Game.Rolls;
using Mistgate.GameData;

namespace Mistgate.Game.DeadValley;

/// <summary>
/// Stat bead rules from the tables. The beads are the OBJECT rows of the DEAD_VALLEY_SCORE bead rows; absorbing one raises
/// its stat buff (OBJECT.BuffId) by BuffOverLap levels, up to the buff's BuffOverlap. A fighter's bead level is the sum of
/// those buff levels. On death (DEAD_VALLEY_SETTING of the info):
///  - the fighter loses ceil(level x Lose_BuffLevel_Rate) levels, at least Lose_BuffLevel, at most what it has;
///  - the lost levels fall as up to Lose_Buff_DropLimit beads, one per stat buff that lost the most levels, each the
///    biggest bead of that buff not worth more than the levels it lost;
///  - a fighter without bead levels drops Lose_Buff_StaticDrop_Value beads picked from Lose_Buff_StaticDrop instead.
/// </summary>
public sealed class DeadValleyBeadRulesRegistry(GameTables data, DeadValleyRulesRegistry rules)
{
    private IReadOnlyDictionary<int, DeadValleyBead>? _beads;

    /// <summary>Every stat bead by OBJECT id.</summary>
    public IReadOnlyDictionary<int, DeadValleyBead> Beads => _beads ??= LoadBeads();

    /// <summary>The stat buffs beads raise.</summary>
    public IReadOnlyList<int> BuffIds => Beads.Values.Select(bead => bead.BuffId).Distinct().Order().ToList();

    public DeadValleyBead? Bead(int objectId) => Beads.GetValueOrDefault(objectId);

    /// <summary>Levels a death costs a fighter with <paramref name="totalLevel"/> bead levels.</summary>
    public int LevelsLost(int totalLevel)
    {
        if (totalLevel <= 0 || rules.Setting is not { } setting)
        {
            return 0;
        }

        var byRate = (int)Math.Ceiling(totalLevel * setting.Float("Lose_BuffLevel_Rate"));

        return Math.Min(totalLevel, Math.Max(setting.Int("Lose_BuffLevel"), byRate));
    }

    /// <summary>Most beads one death drops from the lost levels (Lose_Buff_DropLimit).</summary>
    public int DropLimit => Math.Max(0, rules.Setting?.Int("Lose_Buff_DropLimit") ?? 0);

    /// <summary>The beads that fall for the levels lost per stat buff.</summary>
    public IReadOnlyList<int> DropsFor(IReadOnlyDictionary<int, int> lostByBuff)
    {
        return lostByBuff
            .Where(lost => lost.Value > 0)
            .OrderByDescending(lost => lost.Value)
            .ThenBy(lost => lost.Key)
            .Take(DropLimit)
            .Select(lost => BiggestBead(lost.Key, lost.Value))
            .OfType<DeadValleyBead>()
            .Select(bead => bead.ObjectId)
            .ToList();
    }

    /// <summary>The beads a fighter without bead levels drops (Lose_Buff_StaticDrop, Lose_Buff_StaticDrop_Value of them).</summary>
    public IReadOnlyList<int> StaticDrops()
    {
        if (rules.Setting is not { } setting)
        {
            return [];
        }

        var choices = RewardService.Longs(setting, "Lose_Buff_StaticDrop").Where(id => id > 0).ToList();
        if (choices.Count == 0)
        {
            return [];
        }

        return Enumerable.Range(0, Math.Max(0, setting.Int("Lose_Buff_StaticDrop_Value")))
            .Select(_ => (int)choices[Random.Shared.Next(choices.Count)])
            .ToList();
    }

    /// <summary>
    /// Take <paramref name="count"/> levels off the stat buffs, one at a time from a buff picked by its remaining level;
    /// returns the levels taken per buff.
    /// </summary>
    public static Dictionary<int, int> TakeLevels(IReadOnlyDictionary<int, int> levels, int count)
    {
        var left = levels.Where(level => level.Value > 0).ToDictionary(level => level.Key, level => level.Value);
        var taken = new Dictionary<int, int>();

        for (var i = 0; i < count && left.Count > 0; i++)
        {
            var buffs = left.Keys.ToList();
            var buffId = buffs[WeightedRoll.Index(buffs, id => left[id], ZeroWeightFallback.Uniform)];

            taken[buffId] = taken.GetValueOrDefault(buffId) + 1;
            if (--left[buffId] == 0)
            {
                left.Remove(buffId);
            }
        }

        return taken;
    }

    private DeadValleyBead? BiggestBead(int buffId, int levels)
    {
        return Beads.Values
            .Where(bead => bead.BuffId == buffId && bead.Levels <= levels)
            .OrderByDescending(bead => bead.Levels)
            .ThenBy(bead => bead.ObjectId)
            .FirstOrDefault();
    }

    private Dictionary<int, DeadValleyBead> LoadBeads()
    {
        var objects = data.Table("OBJECT");

        return rules.BeadObjectIds()
            .Distinct()
            .Select(objectId => objects.Find("ObjectId", objectId))
            .OfType<CsvRow>()
            .Where(row => row.Int("BuffId") > 0)
            .Select(row => new DeadValleyBead(row.Int("ObjectId"), row.Int("BuffId"), Math.Max(1, row.Int("BuffOverLap"))))
            .ToDictionary(bead => bead.ObjectId);
    }
}
