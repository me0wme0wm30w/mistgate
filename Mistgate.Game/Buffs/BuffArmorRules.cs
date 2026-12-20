namespace Mistgate.Game.Buffs;

/// <summary>
/// BUFF.BuffArmorType: the stats that move a debuff's hit chance and duration. STATUS ids:
///  1 smite: caster 137 AddSmiteBuffPer, target 138 AddDefSmiteBuffPer;
///  2 debilitation: caster 50 AddDeBuffPer + 123 AddPVPDeBuffPer (PvP) or 131 AddMonDeBuffPer (PvE), target 51 AddDefDeBuffPer +
///    124 AddPVPDefDeBuffPer or 132 AddMonDefDeBuffPer; duration + caster 154 AddDebuffTime;
///  3 curse / silence: caster 52 AddCursePer + 125 or 133, target 53 AddDefCursePer + 126 or 134; duration + caster 155
///  AddCurseTime.
/// PvP = caster and target are both players.
/// </summary>
public static class BuffArmorRules
{
    public const int Smite = 1;
    public const int Debilitation = 2;
    public const int Curse = 3;

    /// <summary>A chance above this (per mille) always hits.</summary>
    private const int CertainChance = 1000;

    private const float MillisecondsPerSecond = 1000f;

    private const int SmiteChanceStatus = 137;
    private const int SmiteResistStatus = 138;
    private const int DebuffChanceStatus = 50;
    private const int DebuffResistStatus = 51;
    private const int PvpDebuffChanceStatus = 123;
    private const int PvpDebuffResistStatus = 124;
    private const int MonsterDebuffChanceStatus = 131;
    private const int MonsterDebuffResistStatus = 132;
    private const int CurseChanceStatus = 52;
    private const int CurseResistStatus = 53;
    private const int PvpCurseChanceStatus = 125;
    private const int PvpCurseResistStatus = 126;
    private const int MonsterCurseChanceStatus = 133;
    private const int MonsterCurseResistStatus = 134;
    private const int DebuffTimeStatus = 154;
    private const int CurseTimeStatus = 155;

    /// <summary>
    /// Per-mille chance of a debuff: Buffprobability + caster bonus - target resist (unrolled for other ApplyTypes).
    /// </summary>
    public static long Chance(
        BuffDef buffDef,
        IReadOnlyDictionary<int, long> caster,
        IReadOnlyDictionary<int, long> target,
        bool pvp)
    {
        var (bonus, resist) = buffDef.ArmorType switch
        {
            Smite => (
                Get(caster, SmiteChanceStatus),
                Get(target, SmiteResistStatus)),
            Debilitation => (
                Get(caster, DebuffChanceStatus) + Get(caster, pvp ? PvpDebuffChanceStatus : MonsterDebuffChanceStatus),
                Get(target, DebuffResistStatus) + Get(target, pvp ? PvpDebuffResistStatus : MonsterDebuffResistStatus)),
            Curse => (
                Get(caster, CurseChanceStatus) + Get(caster, pvp ? PvpCurseChanceStatus : MonsterCurseChanceStatus),
                Get(target, CurseResistStatus) + Get(target, pvp ? PvpCurseResistStatus : MonsterCurseResistStatus)),
            _ => (0L, 0L),
        };

        return buffDef.Probability + bonus - resist;
    }

    /// <summary>
    /// The roll of a debuff: refused when the chance is negative, or when it is at most 1000 and <paramref name="roll"/>
    /// (0..1000) is above it. Buffs (ApplyType 0) and unconditional ones (2) always pass.
    /// </summary>
    public static bool Hits(BuffDef buffDef, long chance, int roll)
    {
        if (!buffDef.IsDebuff)
        {
            return true;
        }

        return chance >= 0 && (chance > CertainChance || roll <= chance);
    }

    /// <summary>
    /// Extra seconds of a finite buff from the caster's duration stats (BuffArmorType 2: 154, 3: 155). The stat unit is
    /// inferred as milliseconds (STATUS.ValueFormat 3, the "time" format shared with AddStunTime).
    /// </summary>
    public static float DurationBonusSeconds(BuffDef buffDef, IReadOnlyDictionary<int, long> caster) =>
        buffDef.ArmorType switch
        {
            Debilitation => Get(caster, DebuffTimeStatus) / MillisecondsPerSecond,
            Curse => Get(caster, CurseTimeStatus) / MillisecondsPerSecond,
            _ => 0f,
        };

    private static long Get(IReadOnlyDictionary<int, long> stats, int id) => stats.GetValueOrDefault(id);
}
