using Mistgate.GameData;

namespace Mistgate.Game.PlayerKill;

/// <summary>
/// The death penalty columns of a STAGE row: experience loss (DeathPenalty_EXP), Internal Injury stacks
/// (DeathPenalty_Injure), and the PK_STEAL rows a death there rolls (DeathPenalty_Steal = StealStageType,
/// DeathPenalty_StealValue = PkStealGrouplId; 0 = no steal).
/// </summary>
public sealed record StageDeathRule(bool ExpLoss, bool Injury, int StealType, int StealGroup)
{
    public static StageDeathRule None { get; } = new(false, false, 0, 0);

    public bool Steals => StealType > 0 && StealGroup > 0;

    public static StageDeathRule From(CsvRow row) => new(
        row.Int("DeathPenalty_EXP") > 0,
        row.Int("DeathPenalty_Injure") > 0,
        row.Int("DeathPenalty_Steal"),
        row.Int("DeathPenalty_StealValue"));
}
