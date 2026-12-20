
using Mistgate.GameData;

namespace Mistgate.Game.Combat;

/// <summary>
/// Damage inputs of one attack, split into a physical part (attack x <see cref="PhysicalMul"/> + <see cref="PhysicalAdd"/>,
/// against physical defense) and a spell part (magic attack x <see cref="MagicMul"/> + <see cref="MagicAdd"/>, against magic
/// defense), selected by the row's DamageType (client UEnum DAMAGE_TYPE: 0 None, 1 Physical, 2 Magic; 3 = both in the data).
/// <see cref="IsSkill"/>: a skill (amplified by SkillDamage 44 / DefSkillDamage 45) rather than a normal attack (159 / 160).
/// <see cref="IsEmpty"/>: the row has no damage numbers; the attacker's higher attack is used at 100 %.
/// </summary>
public sealed record SkillDamage(double PhysicalMul, long PhysicalAdd, double MagicMul, long MagicAdd, bool IsSkill)
{
    public const int Physical = 1, Magic = 2, Both = 3;

    public static SkillDamage None { get; } = new(0, 0, 0, 0, false);

    public bool HasPhysical => PhysicalMul > 0 || PhysicalAdd > 0;

    public bool HasMagic => MagicMul > 0 || MagicAdd > 0;

    public bool IsEmpty => !HasPhysical && !HasMagic;

    /// <summary>
    /// Keep the parts DamageType selects. Physical / Magic with only the other part filled (some Sorcerer skills are
    /// Physical with only MulDamage_1) keep the filled part rather than dealing nothing; None / Both keep both.
    /// </summary>
    public static SkillDamage Select(int damageType, double physMul, long physAdd, double magicMul, long magicAdd, bool isSkill)
    {
        var hasPhysical = physMul > 0 || physAdd > 0;
        var hasMagic = magicMul > 0 || magicAdd > 0;

        var keepPhysical = damageType switch
        {
            Physical => hasPhysical || !hasMagic,
            Magic => !hasMagic && hasPhysical,
            _ => hasPhysical,
        };
        var keepMagic = damageType switch
        {
            Magic => hasMagic || !hasPhysical,
            Physical => !hasPhysical && hasMagic,
            _ => hasMagic,
        };

        return new SkillDamage(
            keepPhysical ? physMul : 0,
            keepPhysical ? physAdd : 0,
            keepMagic ? magicMul : 0,
            keepMagic ? magicAdd : 0,
            isSkill);
    }

    /// <summary>
    /// A player SKILL row at a skill level: MulDamage / MulDamage_1 are percentages (physical / spell), plus LevelUpMulDamage(_1)
    /// and LevelUpAddDamage(_1) per level above 1. SkillType 0 = normal attack.
    /// </summary>
    public static SkillDamage FromSkill(CsvRow? skill, int level)
    {
        if (skill is null)
        {
            return None;
        }

        var levelsUp = Math.Max(0, level - 1);
        var physicalMul = (skill.Float("MulDamage") + skill.Float("LevelUpMulDamage") * levelsUp) / 100.0;
        var physicalAdd = skill.Long("AddDamage") + skill.Long("LevelUpAddDamage") * levelsUp;
        var magicMul = (skill.Float("MulDamage_1") + skill.Float("LevelUpMulDamage_1") * levelsUp) / 100.0;
        var magicAdd = skill.Long("AddDamage_1") + skill.Long("LevelUpAddDamage_1") * levelsUp;

        return Select(skill.Int("DamageType"), physicalMul, physicalAdd, magicMul, magicAdd, skill.Int("SkillType") != 0);
    }

    /// <summary>A SKILL_ATTACK row (monster attacks): MulDamage / MagicDamage in 1/10000, AddDamage / AddMagicDamage flat.</summary>
    public static SkillDamage FromAttack(CsvRow? attack, bool isSkill)
    {
        if (attack is null)
        {
            return None with { IsSkill = isSkill };
        }

        return Select(
            attack.Int("DamageType"),
            attack.Float("MulDamage") / 10000.0,
            attack.Long("AddDamage"),
            attack.Float("MagicDamage") / 10000.0,
            attack.Long("AddMagicDamage"),
            isSkill);
    }

    /// <summary>
    /// A SKILL_ATTACK row at a level (a passive's area strike): MulDamage / MagicDamage + LevelUpMulDamage / LevelUpMagicDamage
    /// per level above 1, in 1/10000; AddDamage / AddMagicDamage + their LevelUp columns, flat.
    /// </summary>
    public static SkillDamage FromAttack(CsvRow attack, int level)
    {
        var levelsUp = Math.Max(0, level - 1);

        return Select(
            attack.Int("DamageType"),
            (attack.Float("MulDamage") + attack.Float("LevelUpMulDamage") * levelsUp) / 10000.0,
            attack.Long("AddDamage") + attack.Long("LevelUpAddDamage") * levelsUp,
            (attack.Float("MagicDamage") + attack.Float("LevelUpMagicDamage") * levelsUp) / 10000.0,
            attack.Long("AddMagicDamage") + attack.Long("LevelUpAddMagicDamage") * levelsUp,
            isSkill: true);
    }
}
