
namespace Mistgate.Game.Combat;

/// <summary>
/// Combat tuning values of SYSTEM_DATA row 1 (server-side levers; the client does not use them). Units as in the table:
/// Base_Accuracy / Base_Critical / Base_CriticalOutcome / Base_Smite per-mille, the rest per-10000. Roles of Base_Accuracy,
/// Min_Accuracy, Base_Critical(Outcome) and the context amplify clamps follow the column names; the soft caps (Per_Critical_Max(_Apply), HPOverPer / HPOverDamagePer, Per_Battle_Diff_Min, Per_Buff_Battle_Diff_Min)
/// are inferred readings. Missing columns fall back to the built-in defaults. <see cref="MonsterKillFloor"/> is an operator
/// choice (DeveloperSettings.MonsterDamageFloor), not a table value.
/// </summary>
public sealed record CombatConstants
{
    public int BaseAccuracy { get; init; }
    public int MinAccuracy { get; init; }
    public int BaseCritical { get; init; }
    public int BaseCriticalOutcome { get; init; }
    public int BaseSmite { get; init; }
    public int HpOverPer { get; init; }
    public int HpOverDamagePer { get; init; }
    public int PvpMin { get; init; }
    public int PvpMax { get; init; }
    public int UserToMonsterMin { get; init; }
    public int UserToMonsterMax { get; init; }
    public int UserToBossMin { get; init; }
    public int UserToBossMax { get; init; }
    public int MonsterToUserMin { get; init; }
    public int MonsterToUserMax { get; init; }
    public int BossToUserMin { get; init; }
    public int BossToUserMax { get; init; }
    public int MonsterToMonsterMin { get; init; }
    public int MonsterToMonsterMax { get; init; }
    public int MonsterToBossMin { get; init; }
    public int MonsterToBossMax { get; init; }
    public int DamageAmplifyMax { get; init; }
    public int PerBuffBattleDiffMin { get; init; }
    public int PerBattleDiffMin { get; init; }
    public int PerCriticalMax { get; init; }
    public int PerCriticalMaxApply { get; init; }
    public int SmiteAmplifyMax { get; init; }
    public int PerNormalAtkMin { get; init; }

    /// <summary>
    /// PK grade from which a player's hits are cut by PKPenaltyDamageMin..Max percent (the most chaotic grade).
    /// </summary>
    public int PkPenaltyGrade { get; init; }
    public int PkPenaltyDamageMin { get; init; }
    public int PkPenaltyDamageMax { get; init; }

    /// <summary>
    /// Operator choice (off = official): the old gear-independent floor MaxHP / (4 + 2 * (grade - 1)) on hits against monsters.
    /// </summary>
    public bool MonsterKillFloor { get; init; }

    /// <summary>The built-in defaults, used for columns missing from SYSTEM_DATA.</summary>
    public static CombatConstants Default { get; } = From(_ => null);

    /// <summary>Build from a SYSTEM_DATA column reader (null = column missing -> built-in default).</summary>
    public static CombatConstants From(Func<string, int?> column) => new()
    {
        BaseAccuracy = column("Base_Accuracy") ?? 950,
        MinAccuracy = column("Min_Accuracy") ?? 3000,
        BaseCritical = column("Base_Critical") ?? 50,
        BaseCriticalOutcome = column("Base_CriticalOutcome") ?? 500,
        BaseSmite = column("Base_Smite") ?? 500,
        HpOverPer = column("HPOverPer") ?? 1500,
        HpOverDamagePer = column("HPOverDamagePer") ?? 2000,
        PvpMin = column("Per_PvP_MinAmplify") ?? -3000,
        PvpMax = column("Per_PvP_MaxAmplify") ?? 3000,
        UserToMonsterMin = column("Per_UserToMonster_MinAmplify") ?? -30000,
        UserToMonsterMax = column("Per_UserToMonster_MaxAmplify") ?? 5000,
        UserToBossMin = column("Per_UserToBoss_MinAmplify") ?? -30000,
        UserToBossMax = column("Per_UserToBoss_MaxAmplify") ?? 30000,
        MonsterToUserMin = column("Per_MonsterToUser_MinAmplify") ?? -3000,
        MonsterToUserMax = column("Per_MonsterToUser_MaxAmplify") ?? 30000,
        BossToUserMin = column("Per_BossToUser_MinAmplify") ?? -3000,
        BossToUserMax = column("Per_BossToUser_MaxAmplify") ?? 30000,
        MonsterToMonsterMin = column("Per_MonsterToMonster_MinAmplify") ?? -3000,
        MonsterToMonsterMax = column("Per_MonsterToMonster_MaxAmplify") ?? 50000,
        MonsterToBossMin = column("Per_MonsterToBoss_MinAmplify") ?? -3000,
        MonsterToBossMax = column("Per_MonsterToBoss_MaxAmplify") ?? 50000,
        DamageAmplifyMax = column("Damage_Amplify_Max") ?? 35000,
        PerBuffBattleDiffMin = column("Per_Buff_Battle_Diff_Min") ?? 2500,
        PerBattleDiffMin = column("Per_Battle_Diff_Min") ?? 3000,
        PerCriticalMax = column("Per_Critical_Max") ?? 2000,
        PerCriticalMaxApply = column("Per_Critical_Max_Apply") ?? 5000,
        SmiteAmplifyMax = column("Smite_Amplify_Max") ?? 25000,
        PerNormalAtkMin = column("Per_NormalAtk_Min") ?? -2000,
        PkPenaltyGrade = column("PKPenaltyGrade") ?? 5,
        PkPenaltyDamageMin = column("PKPenaltyDamageMin") ?? 30,
        PkPenaltyDamageMax = column("PKPenaltyDamageMax") ?? 50,
    };

    /// <summary>The amplify clamp (per-10000) of an attacker / defender pair.</summary>
    public (int Min, int Max) AmplifyRange(DamageContext ctx) => ctx switch
    {
        DamageContext.PvP => (PvpMin, PvpMax),
        DamageContext.UserToMonster => (UserToMonsterMin, UserToMonsterMax),
        DamageContext.UserToBoss => (UserToBossMin, UserToBossMax),
        DamageContext.MonsterToUser => (MonsterToUserMin, MonsterToUserMax),
        DamageContext.BossToUser => (BossToUserMin, BossToUserMax),
        DamageContext.MonsterToMonster => (MonsterToMonsterMin, MonsterToMonsterMax),
        _ => (MonsterToBossMin, MonsterToBossMax),
    };
}
