using Mistgate.GameData;

namespace Mistgate.Game.PlayerKill;

/// <summary>
/// Death penalty rules from the tables: the STAGE death columns (<see cref="StageDeathRule"/>), DEATHPENALTY_EXP by level
/// (Penalty_ExpRate per 10000 of the level's ReqExp, recovery rates / costs, FreeRecovery_Limit), PK_STEAL rows, and the
/// SYSTEM_DATA DeathPenalty_* / PkDrop* values (penalty lifetime, kept log size, free recovery reset, steal level and
/// no-drop buff, pickup limit, drop object lifetime, owner protection and the non-owner share).
/// </summary>
public sealed class DeathPenaltyRulesRegistry(GameTables data)
{
    private const int DefaultExpireHours = 72;
    private const int DefaultResetHours = 24;

    private Dictionary<int, StageDeathRule>? _stages;

    public TimeSpan Lifetime => TimeSpan.FromHours(Positive("DeathPenalty_EXP_ExpireHour", DefaultExpireHours));

    /// <summary>Unrecovered experience losses kept per character (the oldest beyond it are dropped).</summary>
    public int SaveLogMax => Positive("DeathPenalty_EXP_SaveLogMaxCnt", int.MaxValue);

    public TimeSpan FreeRecoveryWindow => TimeSpan.FromHours(Positive("DeathPenalty_EXP_FreeResetHour", DefaultResetHours));

    public int StealRequiredLevel => System("DeathPenalty_Steal_ReqLv");

    /// <summary>State buff after a steal during which the character drops nothing more.</summary>
    public int NoDropBuffId => System("DeathPenalty_Steal_NodroptimeBuffId");

    public int PickupLimit => Positive("DeathPenalty_Steal_GetObjectLimitCnt", int.MaxValue);

    public TimeSpan PickupWindow => TimeSpan.FromHours(Positive("DeathPenalty_Steal_GetObjectLimitResetHour", DefaultResetHours));

    public TimeSpan DropLifetime => TimeSpan.FromSeconds(Positive("PkDropObjectDeleteTime", 1));

    public TimeSpan DropProtection => TimeSpan.FromSeconds(System("PkDropObjectProtectionTimeSec"));

    /// <summary>Percent of a drop object's goods a picker who is not its owner gets.</summary>
    public int NonOwnerPercent => System("PkDropObjectNonOwnerRatio");

    public StageDeathRule Stage(int stageId)
    {
        _stages ??= data.Table("STAGE").Rows
            .GroupBy(row => row.Int("StageID"))
            .ToDictionary(group => group.Key, group => StageDeathRule.From(group.First()));

        return _stages.GetValueOrDefault(stageId) ?? StageDeathRule.None;
    }

    /// <summary>The DEATHPENALTY_EXP row of a level: the first row whose MaxLv reaches it.</summary>
    public CsvRow? ExpRow(int level) =>
        data.Table("DEATHPENALTY_EXP").Rows
            .Where(row => row.Int("MaxLv") >= level)
            .MinBy(row => row.Int("MaxLv"));

    /// <summary>Free recoveries allowed per window: the level row's FreeRecovery_Limit, else SYSTEM_DATA's.</summary>
    public int FreeRecoveryLimit(int level) =>
        ExpRow(level)?.Int("FreeRecovery_Limit") is > 0 and var limit
            ? limit
            : Positive("DeathPenalty_EXP_FreeRecovery_Limit", int.MaxValue);

    /// <summary>
    /// Experience a death costs: Penalty_ExpRate / 10000 of the level's ReqExp, raised by a chaotic grade's
    /// PKGradeEXPPenalty percent, never more than the experience the character has in its level.
    /// </summary>
    public long ExpLoss(int level, long requiredExp, long currentExp, int gradePenaltyPercent)
    {
        var rate = ExpRow(level)?.Long("Penalty_ExpRate") ?? 0;
        var loss = requiredExp * rate / 10000 * (100 + Math.Max(0, gradePenaltyPercent)) / 100;

        return Math.Clamp(loss, 0, Math.Max(0, currentExp));
    }

    /// <summary>The PK_STEAL row of a stage's steal group and type for a victim of <paramref name="grade"/>.</summary>
    public CsvRow? StealRow(StageDeathRule stage, int grade) =>
        data.Table("PK_STEAL").Rows.FirstOrDefault(row =>
            row.Int("PkStealGrouplId") == stage.StealGroup
            && row.Int("StealStageType") == stage.StealType
            && row.Int("PkGradeType") == grade);

    private int System(string column) => data.Table("SYSTEM_DATA").Rows.FirstOrDefault()?.Int(column) ?? 0;

    private int Positive(string column, int fallback) => System(column) is > 0 and var value ? value : fallback;
}
