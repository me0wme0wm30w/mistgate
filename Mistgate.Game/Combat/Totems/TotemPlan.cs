namespace Mistgate.Game.Combat.Totems;

/// <summary>
/// What a passive's SKILL_ATTACK raises (SkillTotem -> TOTEM): <see cref="Count"/> totems of <see cref="TotemId"/> that stand
/// <see cref="Lifetime"/> seconds (SkillTotemTime, else TOTEM.Cleartime) at the opponent when <see cref="AtTarget"/>
/// (SkillTotemTarget 1 or an attack aimed at the enemy, TargetType 1), else at the owner. Each runs its attack chain
/// (TOTEM.SkillAttackID, then NextAttackLink) every <see cref="RepeatSeconds"/> (TOTEM.AttackDelay; 0 = once: the
/// single-blast totems such as 400004 have no delay) while it stands.
/// </summary>
public sealed record TotemPlan(
    int TotemId,
    float Lifetime,
    int Count,
    bool AtTarget,
    IReadOnlyList<TotemStep> Steps,
    float RepeatSeconds)
{
    /// <summary>Seconds after the raise at which each step strikes, every chain run that starts within the lifetime.</summary>
    public IEnumerable<(float At, TotemStep Step)> Schedule()
    {
        var runs = RepeatSeconds > 0 ? (int)Math.Ceiling(Lifetime / RepeatSeconds) : 1;

        return Enumerable.Range(0, Math.Max(1, runs))
            .SelectMany(run => Steps.Select(step => (At: run * RepeatSeconds + step.Offset, Step: step)))
            .Where(entry => entry.At <= Lifetime)
            .OrderBy(entry => entry.At);
    }
}
