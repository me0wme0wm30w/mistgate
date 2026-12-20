
namespace Mistgate.Game.Stats;

/// <summary>
/// A granted SKILL_PASSIVE that fires on a combat trigger (<see cref="PassiveType"/> != 0 or a casting condition), so it is not
/// folded into the stat totals. <see cref="ConditionRaw"/> is the table value, <see cref="Condition"/> the same as a typed
/// value (null when untexted / unknown). Chance (ConditionPer + LVConditionPer per level, in %) and cooldown (CoolTime +
/// LVCoolTime, seconds) are already at the passive's level; <see cref="BuffLink"/> and <see cref="BuffLink1"/> are the buffs
/// the proc attaches, on the passive's owner (<see cref="BuffTargetType"/> 2) or on the other side of the fight (1).
/// <see cref="Abilities"/> are AbilityType_n / AbilityValue_n at that level. For triggered passives AbilityType is NOT a
/// STATUS id: the tooltips read 209001 type 21 = 3000 as "increase DMG by 30 %" and 204035 type 38 = 1500 as 15 % DMG,
/// while STATUS 21 / 38 are RatioPhysicalAttack / AddAtkPVPDamage.
/// </summary>
public sealed record ConditionalPassive(
    int PassiveId,
    int Level,
    int PassiveType,
    int ConditionRaw,
    int ConditionValue1,
    int ConditionValue2,
    int ChancePer,
    int CoolTimeSeconds,
    int BuffLink,
    IReadOnlyList<(int Type, long Value)> Abilities)
{
    /// <summary>Second buff the proc attaches (0 = none).</summary>
    public int BuffLink1 { get; init; }

    /// <summary>
    /// Who the linked buffs go to: 1 = the opponent, 2 = the owner, 3 = the owner's nearby party members except the owner,
    /// 4 = the owner and its nearby party members, 0 = as the buff's own BuffTarget says.
    /// </summary>
    public int BuffTargetType { get; init; }

    /// <summary>Buff the proc gives to the owner's nearby party members, the owner included (0 = none).</summary>
    public int PartyBuffLink { get; init; }

    /// <summary>
    /// SpecialAbilityType (4 = the proc runs SKILL_ATTACK rows <see cref="SpecialAbilityValue1"/> / <see cref="SpecialAbilityValue2"/>,
    /// which raise totems and ground effects).
    /// </summary>
    public int SpecialAbilityType { get; init; }

    public int SpecialAbilityValue1 { get; init; }

    public int SpecialAbilityValue2 { get; init; }

    public PassiveCondition? Condition =>
        Enum.IsDefined(typeof(PassiveCondition), ConditionRaw) ? (PassiveCondition)ConditionRaw : null;

    /// <summary>The linked buffs that are set.</summary>
    public IEnumerable<int> BuffLinks => new[] { BuffLink, BuffLink1 }.Where(buffId => buffId > 0);
}
