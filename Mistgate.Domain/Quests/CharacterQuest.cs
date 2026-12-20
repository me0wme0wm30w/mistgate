namespace Mistgate.Domain.Quests;

/// <summary>Quest progress (_character_quest {QuestIndex, State, CurrentCount, quest_type}).</summary>
public sealed class CharacterQuest
{
    public long CharacterId { get; set; }
    public int QuestIndex { get; set; }
    public QuestState State { get; set; }
    public int CurrentCount { get; set; }
    public int QuestType { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
