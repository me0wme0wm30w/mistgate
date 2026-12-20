using Mistgate.GameData;

namespace Mistgate.Game.Stats;

/// <summary>
/// Reads a SKILL_PASSIVE row at a level: its AbilityType_n / AbilityValue_n effects (+ LevelUpAbilityValue_n per level) and,
/// for a triggered passive, the <see cref="ConditionalPassive"/> combat evaluates (chance and cooldown grow with
/// LVConditionPer / LVCoolTime per level).
/// </summary>
public static class PassiveRows
{
    private const int AbilitySlots = 2;

    /// <summary>Always on: no trigger family and no casting condition, so the effects fold into the stat totals.</summary>
    public static bool IsAlwaysOn(CsvRow passive) => passive.Int("PassiveType") == 0 && passive.Int("CastingCondition") == 0;

    public static List<(int Type, long Value)> Effects(CsvRow passive, int level)
    {
        return Enumerable.Range(1, AbilitySlots)
            .Select(slot => (
                Type: passive.Int($"AbilityType_{slot}"),
                Value: passive.Long($"AbilityValue_{slot}") + passive.Long($"LevelUpAbilityValue_{slot}") * (level - 1)))
            .Where(effect => effect.Type > 0 && effect.Value != 0)
            .ToList();
    }

    /// <summary>The triggered passive at its level.</summary>
    public static ConditionalPassive Triggered(CsvRow passive, int passiveId, int level)
    {
        var chance = passive.Int("ConditionPer") + passive.Int("LVConditionPer") * (level - 1);
        var coolTime = passive.Int("CoolTime") + passive.Int("LVCoolTime") * (level - 1);

        return new ConditionalPassive(
            passiveId,
            level,
            passive.Int("PassiveType"),
            passive.Int("CastingCondition"),
            passive.Int("ConditionValue01"),
            passive.Int("ConditionValue02"),
            chance,
            coolTime,
            passive.Int("BuffLink"),
            Effects(passive, level))
        {
            BuffLink1 = passive.Int("BuffLink1"),
            BuffTargetType = passive.Int("BuffTargetType"),
            PartyBuffLink = passive.Int("PartyBuffLink"),
            SpecialAbilityType = passive.Int("SpecialAbilityType"),
            SpecialAbilityValue1 = passive.Int("SpecialAbilityValue01"),
            SpecialAbilityValue2 = passive.Int("SpecialAbilityValue02"),
        };
    }
}
