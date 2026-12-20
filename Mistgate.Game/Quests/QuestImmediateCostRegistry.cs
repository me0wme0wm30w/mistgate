using Mistgate.GameData;
using Mistgate.GameData.Quests;

namespace Mistgate.Game.Quests;

/// <summary>
/// The quests that can be completed at once: the QUEST_MISSION and QUEST_REQUEST rows whose IsImmediatelyComplete is
/// set, with their ImmediatelyCompleteCostId / ImmediatelyCompleteCount, and the SYSTEM_DATA daily limits of instant
/// completions (MissionImmediatelyCompleteCount for missions, RequestImmediatelyCompleteCount for requests). No other
/// quest table has an instant completion column.
/// </summary>
public sealed class QuestImmediateCostRegistry(GameTables data)
{
    private readonly Lazy<Dictionary<int, QuestImmediateCost>> _byQuest = new(() => Load(data));

    /// <summary>The instant completion cost of a quest; null when it cannot be completed at once.</summary>
    public QuestImmediateCost? Get(int questIndex) => _byQuest.Value.GetValueOrDefault(questIndex);

    /// <summary>The quest types with an instant completion limit.</summary>
    public static int[] QuestTypes => [QuestTable.SubQuestType, QuestTable.RequestQuestType];

    /// <summary>Instant completions a character may use per day for <paramref name="questType"/> (0 when none).</summary>
    public int DailyLimit(int questType)
    {
        var column = questType switch
        {
            QuestTable.SubQuestType => "MissionImmediatelyCompleteCount",
            QuestTable.RequestQuestType => "RequestImmediatelyCompleteCount",
            _ => "",
        };

        return data.Table("SYSTEM_DATA").Rows.FirstOrDefault()?.Int(column) ?? 0;
    }

    private static Dictionary<int, QuestImmediateCost> Load(GameTables data)
    {
        var missions = Costs(data.Table("QUEST_MISSION").Rows, "MissionId", QuestTable.SubQuestType);
        var requests = Costs(data.Table("QUEST_REQUEST").Rows, "RequestId", QuestTable.RequestQuestType);

        return missions
            .Concat(requests)
            .GroupBy(entry => entry.QuestId)
            .ToDictionary(group => group.Key, group => group.First().Cost);
    }

    private static IEnumerable<(int QuestId, QuestImmediateCost Cost)> Costs(
        IEnumerable<CsvRow> rows,
        string idColumn,
        int questType)
    {
        return rows
            .Where(row => row.Int(idColumn) > 0 && row.Int("IsImmediatelyComplete") == 1)
            .Select(row => (
                row.Int(idColumn),
                new QuestImmediateCost(questType, row.Int("ImmediatelyCompleteCostId"), row.Int("ImmediatelyCompleteCount"))));
    }
}
