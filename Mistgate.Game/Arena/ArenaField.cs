namespace Mistgate.Game.Arena;

/// <summary>
/// An Arena field (BATTLE_FIELD_INFO row): its stage, format and entry requirements, and its phase lengths from the
/// stage's INSTANCE_DUNGEON_SETTING: <see cref="WaitSeconds"/> (Timer1 "Wait Time"), <see cref="FightSeconds"/> (Timer2
/// "Combat Time") and <see cref="ClosingSeconds"/> (Timer4, the countdown before everyone is sent back). A round is one
/// wait and one fight, so BattleTime holds <see cref="Rounds"/> of them: 330 s = a Single Match, 990 s = Best of 3.
/// <see cref="WaitingWarps"/> (TeamLocation1/2) are the teams' waiting spots, <see cref="StartWarps"/>
/// (StartTeamLocation1/2) where each team starts the fight.
/// </summary>
public sealed record ArenaField(
    int Id,
    int StageId,
    int StageGroup,
    int Rounds,
    int Persons,
    long MinCombatPoint,
    int EnterLevel,
    long TicketType,
    int TicketCount,
    int WaitSeconds,
    int FightSeconds,
    int ClosingSeconds,
    IReadOnlyList<int> WaitingWarps,
    IReadOnlyList<int> StartWarps)
{
    /// <summary>Round wins that decide the match (1 of 1, 2 of 3).</summary>
    public int WinsNeeded => Rounds / 2 + 1;

    /// <summary>Members per team ("5 vs 5").</summary>
    public int TeamSize => Math.Max(1, Persons / 2);

    /// <summary>The waiting spot (WARP_LOCATION) of a team (1 or 2).</summary>
    public int WaitingWarp(int team) => WaitingWarps[Math.Clamp(team - 1, 0, WaitingWarps.Count - 1)];

    /// <summary>The fight start spot (WARP_LOCATION) of a team (1 or 2).</summary>
    public int StartWarp(int team) => StartWarps[Math.Clamp(team - 1, 0, StartWarps.Count - 1)];
}
