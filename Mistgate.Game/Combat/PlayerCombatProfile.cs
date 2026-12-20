using Mistgate.Game.Stats;

namespace Mistgate.Game.Combat;

/// <summary>
/// A player's defensive stats as used by monster hits (from CharacterStatsService, cached per character): defenses 24 / 26,
/// EVA 29 (+182 against normal monsters), CRIT EVA 31, CRIT DMG Reduction 33, Monster / Boss / All DMG Reduction 42 / 43 / 47,
/// skill / normal-attack DMG Reduction 45 / 160 and the flat "Monster's DMG Reduction" 145, plus the triggered passives that
/// react to being hit (<see cref="Triggers"/>).
/// </summary>
public sealed record PlayerCombatProfile(
    long PhysicalDefense,
    long MagicDefense,
    long Dodge,
    long AvoidCritical,
    long DefCriticalOutcome,
    long DefNormalMonster,
    long DefBoss,
    long DefAll)
{
    public long DodgeVsMonster { get; init; }

    public long DefSkill { get; init; }

    public long DefNormalAttack { get; init; }

    public long MonDefense { get; init; }

    /// <summary>The character's triggered passives (on hit, on crit hit, on evade, on fatal damage...).</summary>
    public IReadOnlyList<ConditionalPassive> Triggers { get; init; } = [];
}
