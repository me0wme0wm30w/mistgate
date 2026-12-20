using Mistgate.GameData;

namespace Mistgate.Game.Instances;

/// <summary>
/// A private-instance dungeon from INSTANCE_DUNGEON_INFO: stage, entry spots (PositionLocation1..15 = WARP_LOCATION ids,
/// one per party slot), entry requirements, the time limit (Timeset seconds; INSTANCE_DUNGEON_SETTING Timer1Time ms when
/// set), the delay before the cleared instance throws everyone out (Timer3Time, default 300 s), clear condition and
/// rewards.
/// </summary>
public sealed record InstanceDef(
    int DungeonId,
    int StageId,
    InstanceKind Kind,
    int EnterLevel,
    int NeedEnterType,
    long NeedEnterTypeSub,
    int NeedEnterCount,
    int NeedCostId,
    long NeedCostCount,
    int CoolTimeSeconds,
    int TimeLimitSeconds,
    int ExitDelaySeconds,
    InstanceClearCondition Clear,
    IReadOnlyList<int> BossIds,
    IReadOnlyList<int> EntryWarpIds,
    long RewardExp,
    IReadOnlyList<(int CostId, long Count)> RewardCosts,
    IReadOnlyList<int> DropIds,
    CsvRow Row)
{
    /// <summary>NeedEnterType: 3 = DUNGEON_TICKET of type NeedEnterTypeSub, 2 = item NeedEnterTypeSub.</summary>
    public const int EnterByTicket = 3, EnterByItem = 2;

    public bool IsParty => Kind != InstanceKind.Solo;

    /// <summary>An Arena match or a Competitive Raid (the contest runs the instance, <see cref="IInstanceContest"/>).</summary>
    public bool IsContest => Kind is InstanceKind.Arena or InstanceKind.CompeteRaid;
}
