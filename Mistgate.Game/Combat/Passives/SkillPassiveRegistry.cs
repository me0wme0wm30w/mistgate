using System.Collections.Concurrent;
using Mistgate.Game.Stats;
using Mistgate.GameData;

namespace Mistgate.Game.Combat.Passives;

/// <summary>
/// Skill-bound combat data: SKILL_SPECIAL_ABILITY.SkillOnlyPassive (triggered passives that only take part in the attacks of
/// their skill, at skill levels SkillMinLv..SkillMaxLv, on the attack TriggerSkillAttackId or on any attack of the skill
/// when it is 0), HaveBuffCheckPassive (the same, only while the caster carries buff HaveBuffCheck: 6101 "while the caster
/// is in Asura state, Bash occurs"), the skill's own "on use" passives (PassiveType 4) and SKILL.SmiteBuffID (a hit of the
/// skill on a target carrying one of these buffs is a bash).
/// An "on use" skill passive with ability 5 (value 10000) makes every attack of the skill hit ("This skill always hits").
/// </summary>
public sealed class SkillPassiveRegistry(StatTableRegistry tables)
{
    /// <summary>"On use" ability: the skill always hits (value 10000).</summary>
    public const int AlwaysHitAbility = 5;

    private const int CertainHit = 10000;

    private readonly ConcurrentDictionary<int, ConditionalPassive?> _passives = new();

    /// <summary>The skill-only triggered passives of a skill attack (buff-gated ones while the caster carries their buff).</summary>
    public List<ConditionalPassive> SkillOnly(int skillId, int skillLevel, IEnumerable<int> attackIds, BuffPicture? ownBuffs = null)
    {
        var attacks = attackIds.ToHashSet();
        var own = ownBuffs ?? BuffPicture.Empty;

        return Rows(skillId, skillLevel)
            .Where(ability => ability.Int("TriggerSkillAttackId") == 0 || attacks.Contains(ability.Int("TriggerSkillAttackId")))
            .SelectMany(ability => PassiveIds(ability, own))
            .Distinct()
            .Select(Passive)
            .OfType<ConditionalPassive>()
            .ToList();
    }

    /// <summary>The skill's "on use" passives (PassiveType 4) at a skill level, whatever attack they are bound to.</summary>
    public List<ConditionalPassive> OnUse(int skillId, int skillLevel, BuffPicture? ownBuffs = null)
    {
        var own = ownBuffs ?? BuffPicture.Empty;

        return Rows(skillId, skillLevel)
            .SelectMany(ability => PassiveIds(ability, own))
            .Distinct()
            .Select(Passive)
            .OfType<ConditionalPassive>()
            .Where(SkillUseConditions.IsSkillUse)
            .ToList();
    }

    /// <summary>Whether every attack of the skill hits at this level ("This skill always hits").</summary>
    public bool AlwaysHits(int skillId, int skillLevel) =>
        OnUse(skillId, skillLevel)
            .SelectMany(passive => passive.Abilities)
            .Any(ability => ability.Type == AlwaysHitAbility && ability.Value >= CertainHit);

    /// <summary>The buffs that turn a hit of the skill into a bash.</summary>
    public int[] SmiteBuffs(int skillId) =>
        tables.SkillRow(skillId) is { } skill ? StatTableRegistry.IdList(skill["SmiteBuffID"]) : [];

    private IEnumerable<CsvRow> Rows(int skillId, int skillLevel) =>
        tables.Match("SKILL_SPECIAL_ABILITY", ("SkillId", skillId))
            .Where(ability => InLevelRange(ability.Int("SkillMinLv"), ability.Int("SkillMaxLv"), skillLevel));

    /// <summary>SkillOnlyPassive, plus HaveBuffCheckPassive while the caster carries buff HaveBuffCheck.</summary>
    private static IEnumerable<int> PassiveIds(CsvRow ability, BuffPicture own)
    {
        var ids = StatTableRegistry.IdList(ability["SkillOnlyPassive"]).AsEnumerable();
        var gate = ability.Int("HaveBuffCheck");

        if (gate > 0 && own.Has(gate))
        {
            ids = ids.Concat(StatTableRegistry.IdList(ability["HaveBuffCheckPassive"]));
        }

        return ids.Where(id => id > 0);
    }

    private static bool InLevelRange(int minLevel, int maxLevel, int level) =>
        level >= minLevel && (maxLevel == 0 || level <= maxLevel);

    /// <summary>A skill-only passive at level 1 (null when the row is missing or always on).</summary>
    private ConditionalPassive? Passive(int passiveId)
    {
        return _passives.GetOrAdd(passiveId, id =>
        {
            var row = tables.PassiveRow(id);

            return row is null || PassiveRows.IsAlwaysOn(row) ? null : PassiveRows.Triggered(row, id, 1);
        });
    }
}
