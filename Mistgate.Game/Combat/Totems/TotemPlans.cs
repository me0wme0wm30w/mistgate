using System.Globalization;
using Mistgate.Game.Stats;
using Mistgate.GameData;

namespace Mistgate.Game.Combat.Totems;

/// <summary>Reads a <see cref="TotemPlan"/> from the SKILL_ATTACK row a passive names and the TOTEM row it raises.</summary>
public static class TotemPlans
{
    /// <summary>SKILL_ATTACK.TargetType of an attack aimed at enemies.</summary>
    public const int EnemyTargets = 1;

    /// <summary>Longest attack chain followed (NextAttackLink).</summary>
    private const int MaxChainSteps = 64;

    /// <summary>The plan of a raise attack (null when it raises no known totem).</summary>
    public static TotemPlan? Build(StatTableRegistry tables, int raiseAttackId)
    {
        if (Attack(tables, raiseAttackId) is not { } raise)
        {
            return null;
        }

        var totemId = raise.Int("SkillTotem");
        if (totemId <= 0 || tables.Table("TOTEM").Find("TotemId", totemId) is not { } totem)
        {
            return null;
        }

        var steps = Chain(tables, totem.Int("SkillAttackID"));
        var lifetime = raise.Float("SkillTotemTime") > 0 ? raise.Float("SkillTotemTime") : totem.Float("Cleartime");
        var repeat = Math.Max(0, totem.Float("AttackDelay"));
        var atTarget = raise.Int("SkillTotemTarget") == 1 || raise.Int("TargetType") == EnemyTargets;

        return new TotemPlan(totemId, lifetime, Math.Max(1, raise.Int("SkillTotemCount")), atTarget, steps, repeat);
    }

    /// <summary>The attack chain from <paramref name="firstAttackId"/> along NextAttackLink.</summary>
    public static List<TotemStep> Chain(StatTableRegistry tables, int firstAttackId)
    {
        var steps = new List<TotemStep>();
        var seen = new HashSet<int>();
        var next = firstAttackId;

        while (next > 0 && steps.Count < MaxChainSteps && seen.Add(next) && Attack(tables, next) is { } row)
        {
            steps.Add(new TotemStep(row, FirstImpact(row["ImpactTime"])));
            next = row.Int("NextAttackLink");
        }

        return steps;
    }

    /// <summary>The first value of an ImpactTime list such as "(0.1)" or "(0.2,0.4)" (0 when empty).</summary>
    public static float FirstImpact(string impactTimes)
    {
        var first = impactTimes.Trim('(', ')', ' ').Split(',').FirstOrDefault() ?? "";

        return float.TryParse(first, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds) ? seconds : 0;
    }

    private static CsvRow? Attack(StatTableRegistry tables, int attackId) =>
        attackId > 0 ? tables.Table("SKILL_ATTACK").Find("AttackId", attackId) : null;
}
