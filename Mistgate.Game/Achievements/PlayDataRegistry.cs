using Mistgate.Game.Characters;
using Mistgate.GameData;

namespace Mistgate.Game.Achievements;

/// <summary>
/// The play-data counters (PLAYDATA) by the events they count. Reach counters (condition 3), score counters (51),
/// highest-total counters (55) and the rows flagged AchievementState 1 hold the highest value reached; every other
/// counter adds up. The fame quests also count daily tasks completed (4404), which the table does not list.
/// </summary>
public sealed class PlayDataRegistry(GameTables data)
{
    private const int ReachCondition = 3;
    private const int ScoreCondition = 51;
    private const int TotalGradeCondition = 55;

    /// <summary>Counters the fame quests use that the play-data table does not list.</summary>
    private static readonly PlayDataDefinition[] Supplements =
    [
        new(4404, PlayDataEvents.QuestType, PlayDataEvents.QuestTypeCondition, PlayDataEvents.DailyQuestType, 0, false),
    ];

    private Dictionary<(int Type, int Condition), List<PlayDataDefinition>>? _byEvent;

    private Dictionary<(int Type, int Condition), List<PlayDataDefinition>> ByEvent => _byEvent ??= Build();

    /// <summary>Every counter the events change, with the amount each takes.</summary>
    public List<PlayDataChange> Changes(IEnumerable<PlayDataEvent> events, long amount)
    {
        var changes = new List<PlayDataChange>();

        foreach (var happened in events)
        {
            if (happened.CounterId > 0)
            {
                changes.Add(new PlayDataChange(happened.CounterId, amount, false));
                continue;
            }

            var counters = ByEvent.GetValueOrDefault((happened.Type, happened.Condition)) ?? [];
            changes.AddRange(counters
                .Where(counter => counter.Matches(happened))
                .Select(counter => new PlayDataChange(counter.Id, counter.ValueOf(amount), counter.Absolute)));
        }

        return changes;
    }

    public IReadOnlyList<PlayDataDefinition> All => ByEvent.Values.SelectMany(counters => counters).ToList();

    private Dictionary<(int Type, int Condition), List<PlayDataDefinition>> Build()
    {
        var definitions = data.Table("PLAYDATA").Rows
            .Select(Definition)
            .Concat(Supplements)
            .DistinctBy(definition => definition.Id);

        return definitions
            .GroupBy(definition => (definition.Type, definition.Condition))
            .ToDictionary(group => group.Key, group => group.ToList());
    }

    private static PlayDataDefinition Definition(CsvRow row)
    {
        var condition = row.Int("ConditionType");
        var absolute = condition is ReachCondition or ScoreCondition or TotalGradeCondition || row.Int("AchievementState") == 1;

        return new PlayDataDefinition(
            row.Int("PlayDataId"),
            row.Int("PlayDataType"),
            condition,
            row.Long("ConditionTypeValue1"),
            row.Long("ConditionTypeValue2"),
            absolute);
    }
}
