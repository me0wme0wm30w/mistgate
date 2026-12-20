namespace Mistgate.Game.CompetitiveRaids;

/// <summary>
/// A Competitive Raid (COMPETE_DUNGEON_INFO row): two teams ("Team A" / "Team B", up to 15 each, at least
/// <see cref="MinPersons"/> players in all) race to land the last hit on the raid's boss. Its schedule (open
/// <see cref="ActiveDays"/> days of every <see cref="LoopWeeks"/>-week cycle from <see cref="LoopStart"/>), entry
/// requirements, rewards (RewardExp and RewardCost01/02 for everyone, the WinDropID / LoseDropID rolls by result), the
/// teams' entry spots (PositionLocationA1..15 / B1..15), and its phases from the stage's INSTANCE_DUNGEON_SETTING:
/// Timer1 "Wait Time", Timer2 "Time Left" (the fight), Timer3 "Reward Time" (after the boss falls) and Timer4 (the
/// countdown before everyone is sent back). The boss is the monster whose death drops the raid's reward boxes; it
/// appears at the heart of the boxes' drop spots.
/// </summary>
public sealed record CompeteRaidDef(
    int DungeonId,
    int StageId,
    int MinPersons,
    long MinCombatPoint,
    int LoopWeeks,
    DateTime LoopStart,
    int ActiveDays,
    int WaitSeconds,
    int FightSeconds,
    int RewardSeconds,
    int ClosingSeconds,
    long RewardExp,
    IReadOnlyList<(int CostId, long Count)> RewardCosts,
    IReadOnlyList<int> WinDrops,
    IReadOnlyList<int> LoseDrops,
    IReadOnlyList<int> TeamAWarps,
    IReadOnlyList<int> TeamBWarps,
    int BossId,
    float[] BossSpot)
{
    /// <summary>The entry spot (WARP_LOCATION) of the n-th member (0-based) of a team (1 = A, 2 = B).</summary>
    public int EntryWarp(int team, int seat)
    {
        var warps = team == 1 ? TeamAWarps : TeamBWarps;

        return warps.Count == 0 ? 0 : warps[Math.Clamp(seat, 0, warps.Count - 1)];
    }

    /// <summary>The raid is open on the content clock day of <paramref name="contentNow"/>.</summary>
    public bool IsOpen(DateTime contentNow)
    {
        var day = (contentNow.Date - LoopStart.Date).Days;
        var cycle = Math.Max(1, LoopWeeks) * 7;

        return day >= 0 && day % cycle < Math.Max(1, ActiveDays);
    }
}
