using Mistgate.Game.Buffs;
using Mistgate.Game.Combat.Passives;
using Mistgate.Game.Stats;
using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.Combat;

/// <summary>
/// One CLIENT_GAME_ATTACK / ATTACK_CHAIN step of a player, resolved once and applied to every target: damage inputs
/// (stats, LEVEL fallback attack, the SKILL physical / spell split at the skill level), the SKILL_ATTACK rows of the step,
/// the skill level and the caster the target debuffs are attached with. <see cref="Blind"/>: the attacker is blinded (every hit does 0).
/// <see cref="AllSkillsBash"/>: a state of the attacker makes every hit a bash. <see cref="OwnBuffs"/>: the attacker's buffs
/// (for buff-gated skill passives and the "while the owner carries" conditions). <see cref="NoPassives"/>: the strike of a
/// totem or ground effect, which fires none of the owner's triggered passives. <see cref="MaxTargets"/> and
/// <see cref="InReach"/>: what the step's rows let it hit.
/// </summary>
public sealed record PlayerStrike(
    PlayerEntity Attacker,
    int SkillId,
    uint SkillStep,
    CharacterStats? Stats,
    int FallbackAttack,
    SkillDamage Damage,
    IReadOnlyList<SkillAttackEffect> Effects,
    int SkillLevel,
    BuffCaster Caster,
    bool Blind)
{
    public bool AllSkillsBash { get; init; }

    public BuffPicture OwnBuffs { get; init; } = BuffPicture.Empty;

    public bool NoPassives { get; init; }

    /// <summary>Reach of a step without SKILL_ATTACK rows (a melee swing).</summary>
    public const float DefaultReach = 500;

    /// <summary>How much farther than its rows reach a hit still lands: the target moved while the packet travelled.</summary>
    public const float LatencyAllowance = 300;

    /// <summary>Most targets the step hits: the largest of its rows (1 without rows).</summary>
    public int MaxTargets => Effects.Count == 0 ? 1 : Effects.Max(effect => effect.MaxTargets);

    /// <summary>
    /// Whether a target at <paramref name="position"/> with a body of <paramref name="radius"/> is within the step's reach
    /// (its farthest row, plus the latency allowance) of the attacker's server position.
    /// </summary>
    public bool InReach(_vector3 position, float radius)
    {
        var reach = Effects.Count == 0 ? DefaultReach : Effects.Max(effect => effect.Reach);

        return PlanarMath.Dist(Attacker.Position, position) <= reach + radius + LatencyAllowance;
    }
}
