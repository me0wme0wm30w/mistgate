using Mistgate.Domain.Quests;

namespace Mistgate.Game.Quests.Requests;

/// <summary>
/// What the request open conditions read about one character: its level, the stage it stands in, its quest log by
/// quest index and the requests already known to it.
/// </summary>
public sealed record RequestFacts(
    int Level,
    int StageId,
    IReadOnlyDictionary<int, CharacterQuest> Quests,
    IReadOnlySet<int> Found)
{
    public bool Finished(long questIndex)
    {
        return questIndex is > 0 and <= int.MaxValue
            && Quests.TryGetValue((int)questIndex, out var quest)
            && quest.State == QuestState.Completed;
    }

    /// <summary>Taken (in progress, done or finished) requests are no longer merely known.</summary>
    public bool Taken(int questIndex) => Quests.ContainsKey(questIndex);
}
