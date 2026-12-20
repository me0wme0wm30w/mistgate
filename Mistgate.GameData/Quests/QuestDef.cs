namespace Mistgate.GameData.Quests;

/// <summary>
/// One quest of the story: its own QUEST_0xx row plus the QuestId-0 rows that follow it, in table order.
/// The client works on exactly this list and runs ONE row at a time: wire state = row index + 1, the quest counter
/// = progress inside the current row. Server-side progress is stored cumulatively in CharacterQuest.CurrentCount (sum
/// of the finished rows' counts plus the current row's count), so <see cref="RowAt"/> recovers the row and
/// <see cref="RowStart"/> the row's own count.
/// </summary>
public sealed record QuestDef(
    int QuestId,
    int StepNo,
    int MissionType,
    int MissionTarget,
    IReadOnlyList<QuestMission> Missions,
    int MissionStageId,
    long RewardExp,
    long RewardGold,
    int RewardCostId,
    long RewardCostCount,
    QuestRewardItem[] RewardItems,
    int QuestType)
{
    public int RequiredCount => Missions.Sum(mission => mission.Count);

    /// <summary>
    /// Kill missions (MissionTarget = MONSTER id) are counted by the server; everything else (NPC talk, scripted,
    /// phasing kill...) completes on client report.
    /// </summary>
    public MissionKind Kind
    {
        get
        {
            return QuestMission.IsKillType((QuestMissionType)MissionType)
                ? MissionKind.ServerCounted
                : MissionKind.ClientDriven;
        }
    }

    /// <summary>Row (mission index) active at a cumulative count; the last row once everything is counted.</summary>
    public int RowAt(int count)
    {
        for (var i = 0; i < Missions.Count; i++)
        {
            if (count < Missions[i].Count)
            {
                return i;
            }

            count -= Missions[i].Count;
        }

        return Missions.Count - 1;
    }

    /// <summary>Cumulative count at which a row starts.</summary>
    public int RowStart(int row)
    {
        var rowsBefore = Math.Clamp(row, 0, Missions.Count);

        return Missions.Take(rowsBefore).Sum(mission => mission.Count);
    }

    /// <summary>Cumulative count at which a row is done.</summary>
    public int RowEnd(int row)
    {
        var mission = Missions[Math.Clamp(row, 0, Missions.Count - 1)];

        return RowStart(row) + mission.Count;
    }

    public bool IsLastRow(int row) => row >= Missions.Count - 1;

    /// <summary>Mission active at a given cumulative count.</summary>
    public QuestMission MissionAt(int count) => Missions[RowAt(count)];
}
