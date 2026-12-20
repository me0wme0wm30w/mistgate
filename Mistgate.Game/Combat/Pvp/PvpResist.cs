using Mistgate.Game.Buffs;
using Mistgate.Game.Stats;

namespace Mistgate.Game.Combat.Pvp;

/// <summary>
/// Whether crowd control lands on a player struck by a player: certain, moved by the attacker's PvP chance boost and the
/// victim's PvP resistance of the kind (per mille, like the debuff chances of <c>BuffArmorRules</c>): stun and bind
/// 121 / 122, knock-down 127 / 128. PvP debuffs and curses (123 - 126) are rolled by the buff attach itself.
/// </summary>
public static class PvpResist
{
    private const int KnockDown = 6;
    private const double PerMille = 1000.0;

    public static bool CrowdControlLands(SkillAttackEffect crowdControl, CharacterStats? attacker, CharacterStats? victim, Random random)
    {
        var chance = Chance(crowdControl, attacker, victim);

        return chance >= 1 || random.NextDouble() < chance;
    }

    /// <summary>Chance 1 + (attacker boost - victim resistance) / 1000, clamped to 0..1.</summary>
    public static double Chance(SkillAttackEffect crowdControl, CharacterStats? attacker, CharacterStats? victim)
    {
        var (chanceStat, resistStat) = crowdControl.CrowdControlType == KnockDown
            ? (StatusId.PvpKnockDownChance, StatusId.PvpKnockDownResist)
            : (StatusId.PvpStunChance, StatusId.PvpStunResist);

        var difference = (attacker?.Get(chanceStat) ?? 0) - (victim?.Get(resistStat) ?? 0);

        return Math.Clamp(1 + difference / PerMille, 0, 1);
    }
}
