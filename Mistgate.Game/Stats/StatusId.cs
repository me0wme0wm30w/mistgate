
namespace Mistgate.Game.Stats;

/// <summary>
/// STATUS.StatusID values used by the stat system. These are the attribute types of ITEM_ATTRIBUTE, ITEM_OPTION,
/// CHARACTER_FORCE_LEVEL, CHARACTER_MASTERY... and the attribute_type of _stat_info on the wire.
/// </summary>
public static class StatusId
{
    public const int MaxHp = 1;
    public const int RatioMaxHp = 2;
    public const int HpRecovery = 3;
    public const int RatioMaxHpPerRecovery = 5;
    public const int MaxMana = 6;
    public const int RatioMaxMana = 7;
    public const int ManaRecovery = 8;
    public const int RatioMaxMpPerRecovery = 10;
    public const int MaxVigor = 11;
    public const int VigorRecovery = 13;

    /// <summary>Dragon rage maximum on top of the class value.</summary>
    public const int AddMaxRage = 15;

    /// <summary>Per 10000 of the rage maximum recovered every vitals tick, on top of the class value.</summary>
    public const int RatioMaxRagePerRecovery = 16;

    public const int PhysicalAttack = 20;
    public const int MagicAttack = 22;
    public const int PhysicalDefense = 24;
    public const int MagicDefense = 26;
    public const int Accuracy = 28;
    public const int Dodge = 29;
    public const int Critical = 30;
    public const int AvoidCritical = 31;
    public const int CriticalOutcome = 32;
    public const int DefCriticalOutcome = 33;

    /// <summary>Bash ATK DMG Boost (per 10000), added to the bash multiplier.</summary>
    public const int SmiteSkillDamage = 34;
    public const int AtkPvpDamage = 38;
    public const int DefPvpDamage = 39;
    public const int AtkNormalMonDamage = 40;
    public const int AtkBossDamage = 41;
    public const int DefNormalMonDamage = 42;
    public const int DefBossDamage = 43;
    public const int SkillDamage = 44;
    public const int DefSkillDamage = 45;
    public const int AtkAllDamage = 46;
    public const int DefAllDamage = 47;

    /// <summary>PvP DMG Boost / Reduction as a ratio of the hit (per 10000).</summary>
    public const int RatioAtkPvpDamage = 66;
    public const int RatioDefPvpDamage = 67;
    public const int MoveSpeed = 76;
    public const int RatioHuntExp = 82;
    public const int RatioQuestExp = 83;
    public const int AddMaxLevel = 104;

    /// <summary>DMG Boost (per 10000), accuracy and critical rating against chaotic players.</summary>
    public const int AtkChaoticDamage = 150;
    public const int AccuracyVsChaotic = 162;
    public const int CriticalVsChaotic = 163;

    /// <summary>DMG Boost (per 10000) against players on the wanted list.</summary>
    public const int AtkWantedDamage = 152;

    /// <summary>PvP crowd control chance boosts and resistances (per mille): stun, knock-down.</summary>
    public const int PvpStunChance = 121;
    public const int PvpStunResist = 122;
    public const int PvpKnockDownChance = 127;
    public const int PvpKnockDownResist = 128;

    /// <summary>
    /// Flat "Monster's DMG Boost" / "Monster's DMG Reduction" (MONSTER.MonAttackDamage / MonDefense on monsters).
    /// </summary>
    public const int MonAttackDamage = 144;
    public const int MonDefense = 145;

    /// <summary>Normal ATK DMG Boost / Reduction (percent stats, 1/10000).</summary>
    public const int AtkNormalAtkDamage = 159;
    public const int DefNormalAtkDamage = 160;

    /// <summary>Accuracy / EVA against normal (non-boss) monsters (rating).</summary>
    public const int AccuracyVsNormalMonster = 181;
    public const int DodgeVsNormalMonster = 182;
}
