using Mistgate.Game.Buffs;
using Mistgate.Game.Skills;
using Mistgate.Game.Stats;
using Mistgate.Game.World;

namespace Mistgate.Game.Combat.Passives;

/// <summary>
/// "On use" passives (PassiveType 4) of a player casting a skill: the caster's granted ones (on any cast, on an Ultimate)
/// plus the skill's own ones at its level (<see cref="SkillPassiveRegistry.OnUse"/>), matched by
/// <see cref="SkillUseConditions"/> (a plain cast, a cast under crowd control, a cast while carrying a buff). Fired ones go
/// through <see cref="PassiveEffectRegistry"/> on the caster's side (its buffs, the party's, totems) and heal the caster by
/// their ability 39 share of its max HP.
/// </summary>
public sealed class SkillUsePassiveService(
    SkillService skills,
    SkillPassiveRegistry skillPassives,
    PassiveTriggerRegistry triggers,
    PassiveEffectRegistry effects,
    BuffRegistry buffs,
    VitalsRegenRegistry vitals)
{
    /// <summary>The first step of a cast went through: fire the caster's "on use" passives.</summary>
    public async Task<List<ConditionalPassive>> OnCastAsync(PlayerEntity caster, int skillId, DateTime now, Random random)
    {
        if (caster.Hp <= 0 || skills.Def(skillId) is not { } skill)
        {
            return [];
        }

        var level = (await skills.FindAsync(caster.CharacterId, skillId))?.SkillLevel ?? 1;
        var self = BuffRegistry.Player(caster.CharacterId);
        var own = BuffPicture.Of(buffs.List(self));
        var trigger = new SkillUseTrigger(SkillCastService.RageCost(skill) > 0, buffs.ControlOf(self), own);

        var granted = buffs.LastStats(caster.CharacterId)?.ConditionalPassives ?? [];
        var candidates = granted.Where(SkillUseConditions.IsSkillUse).Concat(skillPassives.OnUse(skillId, level, own));
        var fired = triggers.Fire(caster.CharacterId, candidates, passive => SkillUseConditions.Matches(passive, trigger), now, random);

        await effects.ApplyAsync(caster, fired);
        await HealAsync(caster, fired);

        return fired;
    }

    private async Task HealAsync(PlayerEntity caster, IReadOnlyList<ConditionalPassive> fired)
    {
        var heal = (long)(caster.MaxHp * SkillUseConditions.Heal(fired));
        if (heal <= 0 || caster.Hp <= 0)
        {
            return;
        }

        caster.Heal(heal);
        await vitals.PushAsync(caster);
    }
}
