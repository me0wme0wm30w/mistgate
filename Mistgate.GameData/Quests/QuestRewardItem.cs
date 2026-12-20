using System.Globalization;

namespace Mistgate.GameData.Quests;

/// <summary>
/// A quest reward item: the quest tables list one item id per class, in class id order ("(class 1, class 2, ...)"),
/// or a single id for every class. A class without its own entry gets the first one; an id of 0 gives nothing.
/// </summary>
public sealed record QuestRewardItem(IReadOnlyList<int> ItemIds, int Count)
{
    public bool IsEmpty => ItemIds.All(id => id <= 0) || Count <= 0;

    public int ItemFor(int classId)
    {
        if (ItemIds.Count == 0)
        {
            return 0;
        }

        return classId >= 1 && classId <= ItemIds.Count ? ItemIds[classId - 1] : ItemIds[0];
    }

    /// <summary>The reward of a row's item id column and its count column.</summary>
    public static QuestRewardItem From(CsvRow row, string idColumn, string countColumn)
    {
        var ids = row[idColumn]
            .Trim('(', ')', ' ')
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(text => int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id) ? id : 0)
            .ToList();

        return new QuestRewardItem(ids, row.Int(countColumn));
    }
}
