namespace Mistgate.Game.Stats;

/// <summary>
/// SKILL_PASSIVE.CastingCondition: when a triggered passive fires (PassiveType = trigger family, ConditionValue01/02 refine it,
/// ConditionPer = proc %, CoolTime = seconds). A native server enum with no client UEnum; names come from the official tooltips
/// (PassiveExplain) or, for conditions without one, from the skill-level tooltips (SKILL.SpecialToolTip) of the skills whose
/// SKILL_SPECIAL_ABILITY rows list the passive, read against the ConditionValue columns; docs/passive-conditions.md keeps the
/// evidence and the values still unknown (108, 171, 174, 175, 183, 211, 213, 237, 242) or not handled (241).
/// Recurring value sets: a "crowd control type" is SKILL_ATTACK / BUFF_ATTACK CrowdControlType (2 stun, 4 freeze, 6 knock-down,
/// 11 terrify); a "buff category" is BUFF.BuffArmorType (2 debilitation, 3 silence / curse, 4 blind, 5 shield, 6 immortal).
/// </summary>
public enum PassiveCondition
{
    /// <summary>Always on (PassiveType 0): a stat passive folded into the totals.</summary>
    Always = 0,
    OnAttack = 11,

    /// <summary>
    /// On the hit of the attack's ConditionValue01-th target (2303 "more targets mean less power": 1 target +100 %, 7 targets
    /// +25 %; 6105 "recovers HP by 1 % per target (hits up to 7 targets)": one passive per target index 1..7).
    /// </summary>
    OnAttackNthTarget = 13,

    /// <summary>On attack, target HP at most ConditionValue01 % (209001).</summary>
    OnAttackTargetHpAtMost = 17,

    /// <summary>On attack, target HP at least ConditionValue01 % (209002).</summary>
    OnAttackTargetHpAtLeast = 18,
    OnCritAttack = 19,
    OnBashAttack = 20,

    /// <summary>
    /// On attacking a target that carries buff ConditionValue01 (the skill's bash condition: "when Dazed, Bash occurs").
    /// </summary>
    OnAttackTargetBuff = 21,

    /// <summary>On ranged attack, ConditionValue01 = range.</summary>
    OnRangedAttack = 23,

    /// <summary>On attacking a target from behind (641053: 4110 "upon attacking from the target's behind, All ATK DMG +20 %").</summary>
    OnBackAttack = 25,

    /// <summary>
    /// On attacking a target held by crowd control type ConditionValue01 (1601 "when Stunned, Skill ATK DMG +35 %" = 2,
    /// 1401 "upon attacking the target that is Knocked Down" = 6, 6104 "upon attacking a Terrified target" = 11).
    /// </summary>
    OnAttackControlledTarget = 26,
    OnAttackCharacter = 27,

    /// <summary>
    /// On attacking a monster of MonGrade ConditionValue01 or more ("upon attacking monsters" = 1, "upon attacking bosses" = 4
    /// in 2301 / 4101 / 4109).
    /// </summary>
    OnAttackMonster = 28,

    /// <summary>
    /// On attacking a monster of MonGrade ConditionValue01 or less (always 3: 2301 lists it as "upon attacking monsters" next
    /// to the grade-4 "upon attacking bosses" passive; 1302 "Stun the monster").
    /// </summary>
    OnAttackMonsterUpToGrade = 29,

    /// <summary>
    /// On attacking a target carrying a buff of category ConditionValue01 (204030 "a blinded enemy" = 4, 204032 "a silenced
    /// enemy" = 3, 209005 "an enemy with a Shield" = 5, 209006 "an enemy in the Immortal state" = 6).
    /// </summary>
    OnAttackTargetBuffCategory = 30,

    /// <summary>On attacking a target carrying buff ConditionValue01 or ConditionValue02: a bash ("when Confused or Chilled, Bash occurs").</summary>
    OnAttackTargetEitherBuff = 31,

    /// <summary>On attacking a target carrying both buffs ConditionValue01 and ConditionValue02 (3101 "both Damaged Weapon and Armor").</summary>
    OnAttackTargetBothBuffs = 32,

    /// <summary>
    /// On attacking a target carrying buff ConditionValue01 with at least ConditionValue02 stacks (2301 "when Chilled, +0 % / +10 %
    /// / +15 %": the passive starts at 2 stacks).
    /// </summary>
    OnAttackTargetStacksAtLeast = 33,

    /// <summary>
    /// On attacking a target carrying buff ConditionValue01 with exactly ConditionValue02 stacks (one passive per stack tier:
    /// 2501 "when in Darkness, -8 % / -12 % / -16 %").
    /// </summary>
    OnAttackTargetStacks = 35,

    /// <summary>
    /// On attacking a character carrying buff ConditionValue01 with exactly ConditionValue02 stacks (2111 "when the character is
    /// Chilled, 10 % / 20 % / 30 % chance": ConditionPer grows with the tier).
    /// </summary>
    OnAttackCharacterStacks = 36,

    /// <summary>
    /// On attacking while the owner carries a buff of category ConditionValue01 (1101 "if used while Silenced to attack the
    /// target" = 3).
    /// </summary>
    OnAttackWhileOwnBuffCategory = 37,

    /// <summary>
    /// On attacking while the owner carries buff ConditionValue01 with exactly ConditionValue02 stacks (6110 "+15 % per hit taken,
    /// max 10 stacks": 1500 x tier for tiers 1..10).
    /// </summary>
    OnAttackWithOwnStacks = 40,
    OnHit = 101,

    /// <summary>On being hit with own HP at most ConditionValue01 %.</summary>
    OnHitSelfHpAtMost = 102,
    OnCritHit = 103,

    /// <summary>On one hit of at least ConditionValue01 % of own max HP.</summary>
    OnBigHit = 106,
    OnFatalDamage = 107,

    /// <summary>
    /// On being hit by a character while carrying buff ConditionValue01 (120523: reflect part of the damage while the
    /// shield buff is up).
    /// </summary>
    OnHitByCharacterWithBuff = 109,

    /// <summary>On being hit by a character (204020 "Upon being hit by a character, ...").</summary>
    OnHitByCharacter = 110,
    OnHitWhileStunned = 111,
    OnRangedHit = 113,
    OnEvade = 114,
    OnDivineWater = 121,

    /// <summary>On casting the skill ("[Effect on use]" of the skill-level tooltips: 1101 Rampant buffs, 6105 "upon casting, recovers HP").</summary>
    OnSkillUse = 131,

    /// <summary>On casting the skill: the party member with the lowest HP (3501 "party member with the lowest HP's All DMG Reduction").</summary>
    OnSkillUseLowestHpAlly = 134,

    /// <summary>On casting the skill, aimed by BuffTargetType at the owner or the party (3501 / 3503 "Party's ...", "except yourself").</summary>
    OnSkillUseParty = 135,

    /// <summary>On casting the skill while held by crowd control type ConditionValue01 (1502 "when Stunned, additional EVA" = 2, 4).</summary>
    OnSkillUseWhileControlled = 137,
    OnUltimate = 138,

    /// <summary>
    /// On casting the skill while carrying buff ConditionValue01 (6112 "when used while in Full Blood", 7190 "while in Fighting
    /// Soul of Transcendence").
    /// </summary>
    OnSkillUseWithOwnBuff = 139,
    OnSilenced = 172,
    OnBlinded = 173,
    OnFatalImmortal = 181,
    OnKnockedDown = 191,
    OnStunned = 192,
    OnResurrect = 212,

    /// <summary>On every damaging hit of the skill (5304 "recovers 100 % / 250 % ... of DMG dealt as HP": AbilityType 29).</summary>
    OnDamageDealt = 221,
    OnKill = 222,

    /// <summary>On a hit that inflicts crowd control type ConditionValue01 ("upon knocking down an enemy" = 6).</summary>
    OnKnockdownDealt = 224,

    /// <summary>On defeating a character (5304 / 4113 "upon defeating a character, recovers HP / Vitality").</summary>
    OnKillCharacter = 226,

    /// <summary>On a bash attack; the heal is AbilityType 29 = value / 10000 of the damage dealt.</summary>
    OnBashHeal = 228,

    /// <summary>Own MP at most ConditionValue01 %.</summary>
    SelfMpAtMost = 238,

    /// <summary>
    /// On fatal damage, death delayed (3504 "delays death for 5 sec when killed (cooldown 120 sec)"). Named only: a delayed
    /// death (the player dies when the linked buff ends) is not implemented, so the passive does not fire.
    /// </summary>
    OnFatalDelay = 241,
    OnEvadeUse = 245,
    OnEvadeUseSelfHpAtMost = 246,
}
