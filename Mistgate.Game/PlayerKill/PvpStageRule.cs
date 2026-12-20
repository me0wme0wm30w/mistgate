using Mistgate.GameData;

namespace Mistgate.Game.PlayerKill;

/// <summary>
/// The PK columns of a STAGE row: whether players may fight each other there (PkOnOff, or PkOnOffNonPK on a non-PK world)
/// and whether a kill there moves alignment points and marks the aggressor (PKtendency).
/// </summary>
public sealed record PvpStageRule(bool PvpOn, bool PvpOnNonPkWorld, bool Tendency)
{
    public static PvpStageRule None { get; } = new(false, false, false);

    public bool Allows(bool nonPkWorld) => nonPkWorld ? PvpOnNonPkWorld : PvpOn;

    public static PvpStageRule From(CsvRow row) => new(
        row.Int("PkOnOff") > 0,
        row.Int("PkOnOffNonPK") > 0,
        row.Int("PKtendency") > 0);
}
