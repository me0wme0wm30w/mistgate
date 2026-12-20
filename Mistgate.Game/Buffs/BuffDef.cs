namespace Mistgate.Game.Buffs;

/// <summary>
/// A BUFF row (client table columns + server-only columns), as the table data uses them:
///  BuffUseType 0 system, 1 active skill, 2 item, 3 passive skill, 4 world boost, 5 sanctum, 7 king, 8 emperor,
///   9 altar reward, 10 hot time, 11 pioneer, 51 field object (client: display order only);
///  ApplyType 0 buff (blocked by 4036, dispelled by 4036, no probability roll), 1 debuff (blocked by 4002/4003,
///   cleansed by 4002, probability roll with BuffArmorType stats), 2 unconditional (no checks, never removed);
///  BuffTarget 1 = self, 0 = hit target; BuffType 0 instant, 1 duration, 2 periodic;
///  UpdateRule 1 = ignore re-apply while active; 0 = stack up to BuffOverlap (level change re-applies) and reset the timer,
///   at max stacks only reset the timer, without stacking a same level resets the timer and a different level replaces;
///  KeepType_Die / _StageOut / _LogOut 1 = kept (server-only); Buffprobability per mille (debuffs only);
///  TimeType 1 = play-time timer (server-only; confirmed by data); BuffTimeAlignType 1 = end aligned to the daily reset
///   (server-only; Mission Tag only; rounding unverified); BuffTime + LevelUpBuffTime*(level-1) seconds (0 = infinite),
///   + BuffArmorType 2/3 duration stats (STATUS 154 / 155).
/// Also: BuffOverlap = max stacks (0 = none); OverLapCallGroupID -> BUFF_OVERLAPCALL; BuffAttackID -> BUFF_ATTACK;
///  PassiveID = SKILL_PASSIVE granted while active; detachBuffID = buffs removed when this one attaches; AppearBuff 1 = shown
///  to others.
/// BuffUseType values 4..51: 4 world / server boosts (Boosting World, altar destruction),
///  5 sanctum (GUILD_WAR_SANCTUM.RewardBuffid), 7 king and 8 emperor dominion buffs (GUILD_DOMINION_BUFF), 9 Dragon's Energy
///  altar rewards (GUILD_WAR_ALTAR), 10 EXP hot time, 11 Pioneer Dragonian, 51 field-object buffs (OBJECT.BuffId); the server
///  does not branch on it.
/// </summary>
public sealed record BuffDef(
    int Id,
    int UseType,
    int ApplyType,
    bool OnSelf,
    int UpdateRule,
    bool KeepOnDie,
    bool KeepOnStageOut,
    bool KeepOnLogout,
    int ArmorType,
    int Probability,
    int MaxStacks,
    int OverlapCallGroup,
    int BuffAttackId,
    bool PlayTimeOnly,
    BuffKind Kind,
    bool AlignToReset,
    float Time,
    float LevelUpTime,
    IReadOnlyList<BuffEffect> Effects,
    int[] PassiveIds,
    int[] DetachIds,
    bool AppearBuff)
{
    /// <summary>Duration in seconds at a level; 0 = infinite.</summary>
    public float DurationAt(int level) => Math.Max(0, Time + LevelUpTime * Math.Max(0, level - 1));

    /// <summary>ApplyType 0: blocked and dispelled by 4036, never rolled.</summary>
    public bool IsBuff => ApplyType == 0;

    /// <summary>ApplyType 1: blocked by 4002 / 4003, cleansed by 4002, rolled against Buffprobability.</summary>
    public bool IsDebuff => ApplyType == 1;

    /// <summary>ApplyType 2 (any other value): no immunity check, no probability roll, never dispelled / cleansed.</summary>
    public bool Unconditional => ApplyType is not (0 or 1);

    public bool Removable => ApplyType is 0 or 1;

    /// <summary>
    /// UpdateRule 1: a re-apply while the buff is active is dropped (no stack, refresh, level change or packet).
    /// </summary>
    public bool IgnoresReapply => UpdateRule == 1;

    public bool HasState(int index) => States.Any(effect => effect.Index == index);

    /// <summary>
    /// True when one of this buff's 40xx states is <paramref name="index"/> with the value <paramref name="value"/>.
    /// </summary>
    public bool HasStateValue(int index, long value)
    {
        return States.Any(effect => effect.Index == index && effect.Value == value);
    }
    public IEnumerable<BuffEffect> States =>
        Effects.Where(effect => effect.Type is BuffIndexType.State or BuffIndexType.StateEx);
    public bool HasStats => Effects.Any(effect => effect.Type == BuffIndexType.Status) || PassiveIds.Length > 0;
}
