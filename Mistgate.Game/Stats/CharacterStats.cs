
namespace Mistgate.Game.Stats;

/// <summary>
/// A character's computed stats (final values after the STATUS_CALCULATE ratios), keyed by <see cref="StatusId"/> in
/// <see cref="All"/>; the common ones are exposed as properties. The game has a single attack value per type (no min/max).
/// Percent-like stats (critical, damage bonuses...) are in the table's own units (1/10000 or 1/100 depending on the stat).
/// </summary>
public sealed record CharacterStats(int ClassId, int Level, IReadOnlyDictionary<int, long> All, int CombatPoint)
{
    /// <summary>Granted passives whose stats depend on a combat condition (not included in <see cref="All"/>).</summary>
    public IReadOnlyList<ConditionalPassive> ConditionalPassives { get; init; } = [];

    /// <summary>
    /// All granted SKILL_PASSIVE ids and levels (always-on ones are already folded into <see cref="All"/>).
    /// </summary>
    public IReadOnlyDictionary<int, int> Passives { get; init; } = new Dictionary<int, int>();

    public long Get(int statusId) => All.GetValueOrDefault(statusId);

    public int MaxHp => (int)Math.Clamp(Get(StatusId.MaxHp), 1, int.MaxValue);
    public int MaxMana => (int)Math.Clamp(Get(StatusId.MaxMana), 0, int.MaxValue);
    public int MaxVigor => (int)Math.Clamp(Get(StatusId.MaxVigor), 0, int.MaxValue);
    public long HpRecovery => Get(StatusId.HpRecovery);
    public long ManaRecovery => Get(StatusId.ManaRecovery);
    public long PhysicalAttack => Get(StatusId.PhysicalAttack);
    public long MagicAttack => Get(StatusId.MagicAttack);
    public long PhysicalDefense => Get(StatusId.PhysicalDefense);
    public long MagicDefense => Get(StatusId.MagicDefense);
    public long Accuracy => Get(StatusId.Accuracy);
    public long Evasion => Get(StatusId.Dodge);
    public long Critical => Get(StatusId.Critical);
    public long AvoidCritical => Get(StatusId.AvoidCritical);
    public long CriticalDamage => Get(StatusId.CriticalOutcome);
    public long CriticalDamageReduction => Get(StatusId.DefCriticalOutcome);
    public long PvpAttack => Get(StatusId.AtkPvpDamage);
    public long PvpDefense => Get(StatusId.DefPvpDamage);
    public long MonsterAttack => Get(StatusId.AtkNormalMonDamage);
    public long MonsterDefense => Get(StatusId.DefNormalMonDamage);
    public long BossAttack => Get(StatusId.AtkBossDamage);
    public long BossDefense => Get(StatusId.DefBossDamage);
    public long SkillDamage => Get(StatusId.SkillDamage);
    public long SkillDefense => Get(StatusId.DefSkillDamage);
    public long AllDamage => Get(StatusId.AtkAllDamage);
    public long AllDefense => Get(StatusId.DefAllDamage);
}
