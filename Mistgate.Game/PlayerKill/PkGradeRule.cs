using Mistgate.GameData;

namespace Mistgate.Game.PlayerKill;

/// <summary>
/// One PK_GRADE row: the alignment point range of the grade (1 the best .. 5 the most chaotic), the points a killer of
/// this grade gets for killing an innocent player (GetPkPoint) or a chaotic one (PkChaoUserKillPoint) and for a monster kill
/// (PkMonsterKillPoint), the protection buff a PK victim gets (BuffId), the standing debuff of a chaotic grade
/// (PKGradeAttachBuffId), its extra death experience loss (PKGradeEXPPenalty) and the Internal Injury stacks a victim of this
/// grade takes from a death at PanaltyBuffReqLv or above.
/// </summary>
public sealed record PkGradeRule(
    int Grade,
    int PointMin,
    int PointMax,
    int InnocentKillPoints,
    int MonsterKillPoints,
    int ChaoticKillPoints,
    int ProtectionBuffId,
    int GradeBuffId,
    int InjuryRequiredLevel,
    int InjuryBuffId,
    int InjuryStacks)
{
    /// <summary>Extra death experience loss of the grade, in percent of the normal loss (PKGradeEXPPenalty).</summary>
    public int ExpPenaltyPercent { get; init; }

    /// <summary>Reputation points the hunter earns for defeating a bounty target of this grade (WantedFamePoint).</summary>
    public int WantedFamePoints { get; init; }

    public bool Contains(int points) => points >= PointMin && points <= PointMax;

    public static PkGradeRule From(CsvRow row) => new(
        row.Int("PkGradeType"),
        row.Int("PkPointMin"),
        row.Int("PkPointMax"),
        row.Int("GetPkPoint"),
        row.Int("PkMonsterKillPoint"),
        row.Int("PkChaoUserKillPoint"),
        row.Int("BuffId"),
        row.Int("PKGradeAttachBuffId"),
        row.Int("PanaltyBuffReqLv"),
        row.Int("PanaltyBuffId"),
        row.Int("PanaltyBuffCnt"))
    {
        ExpPenaltyPercent = row.Int("PKGradeEXPPenalty"),
        WantedFamePoints = row.Int("WantedFamePoint"),
    };
}
