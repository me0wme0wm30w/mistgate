
namespace Mistgate.Game.Buffs;

/// <summary>
/// Known BuffIndex values of BuffIndexType 2 (effects) and 3 (states). Meanings come from the BUFF rows' own names /
/// tooltips (STRING_TEMPLATE BuffName / BuffExplain); the client has no enum for them.
/// </summary>
public static class BuffEffectId
{
    // ---- BuffIndexType 2: effects (applied on attach for Instant buffs, every second for Periodic ones)

    /// <summary>Fire DoT: owner ATK * value / 10000 per tick ("Dragon Breath").</summary>
    public const int DotAttackRatio = 2001;

    /// <summary>Bleed: owner ATK * value / 10000 per tick.</summary>
    public const int DotBleed = 2002;

    /// <summary>Poison: owner ATK * value / 10000 per tick ("% of the monster's ATK").</summary>
    public const int DotPoison = 2003;

    /// <summary>Burn ("Fire Flare"): owner ATK * value / 10000 per tick.</summary>
    public const int DotBurn = 2004;

    /// <summary>Damage of value / 10000 of the target's current HP per tick (Periodic buffs only).</summary>
    public const int DotCurrentHp = 2005;

    /// <summary>Flat damage per tick (bleed stacks).</summary>
    public const int DotFlat = 2006;

    /// <summary>Recover a flat amount of HP (HP potions).</summary>
    public const int HealHp = 2021;

    /// <summary>Recover value / 10000 of max HP.</summary>
    public const int HealHpRatio = 2022;

    /// <summary>Recover a flat amount of HP ("Vitality") from skills.</summary>
    public const int HealVitality = 2023;

    /// <summary>Recover value / 10000 of max HP ("Vitality Recovery %").</summary>
    public const int HealVitalityRatio = 2024;

    /// <summary>Recover a flat amount of MP (MP potions).</summary>
    public const int HealMana = 2025;

    /// <summary>Recover value / 10000 of max MP (Divine Water, MP recovery).</summary>
    public const int HealManaRatio = 2026;

    /// <summary>Heal of owner ATK * value / 10000 ("Recovers HP by x% ATK per sec").</summary>
    public const int HealAttackRatio = 2027;

    /// <summary>Recover value / 10000 of max HP ("Recovers Vitality by x%").</summary>
    public const int HealVitalityRatio2 = 2032;

    // ---- BuffIndexType 3: states

    /// <summary>Exhaust: recovery effects reduced by value / 10000 (all when 0).</summary>
    public const int Exhaust = 4001;

    /// <summary>
    /// Crowd-control / debuff immunity (Frost Shield): blocks new debuffs (ApplyType 1) and cleanses the active ones on attach.
    /// </summary>
    public const int ImmuneDebuff = 4002;

    /// <summary>
    /// Invincible: takes no damage and no new debuffs (Frozen Block, revival / warp protection 90001, admin mode).
    /// </summary>
    public const int Invincible = 4003;

    /// <summary>Uninterruptable (super armor): no crowd control.</summary>
    public const int SuperArmor = 4004;

    /// <summary>Damage immunity with super armor (Frost Shield, Invincible 1230).</summary>
    public const int ImmuneDamage = 4005;

    /// <summary>Immortal: HP cannot drop below 1.</summary>
    public const int Immortal = 4006;

    /// <summary>Magic Shield: damage reduced by value / 10000.</summary>
    public const int DamageShield = 4011;

    public const int Stealth = 4012;

    /// <summary>Ricochet: value / 10000 of the damage taken is reflected to the attacker.</summary>
    public const int Reflect = 4013;

    /// <summary>Prevents one fatal blow (Immortal / Resurrect).</summary>
    public const int Undying = 4014;

    /// <summary>HP recovery rate +value / 10000.</summary>
    public const int HpRecoveryBoost = 4016;

    /// <summary>MP recovery rate +value / 10000.</summary>
    public const int MpRecoveryBoost = 4017;

    /// <summary>Silence: cannot use skills.</summary>
    public const int Silence = 4019;

    public const int Taunt = 4021;

    /// <summary>PK protection.</summary>
    public const int PlayerKillProtection = 4027;

    /// <summary>Every skill hit of the holder is a bash ("Applies all skills as Bash").</summary>
    public const int AllSkillsBash = 4030;

    /// <summary>Blind: attacks miss.</summary>
    public const int Blind = 4031;

    /// <summary>
    /// The buff id <c>value</c> cannot attach while this state is active ("You cannot receive the Radiant Flame effect").
    /// </summary>
    public const int BlockBuff = 4032;

    /// <summary>
    /// Removes the target's buffs (ApplyType 0) on attach, and blocks new ApplyType 0 buffs while active ("Buff Removal").
    /// </summary>
    public const int Dispel = 4036;

    /// <summary>
    /// Buffs carrying the effect / state <c>value</c> cannot attach while this is active ("No Invincibility": 4003).
    /// </summary>
    public const int BlockEffect = 4043;

    /// <summary>Evade disabled.</summary>
    public const int NoEvade = 4045;

    /// <summary>Removes the target's buffs that carry state <c>value</c> (e.g. 4012 stealth).</summary>
    public const int RemoveState = 4048;

    /// <summary>Sealed / untouchable (4055: invincible).</summary>
    public const int Sealed = 4055;
}
