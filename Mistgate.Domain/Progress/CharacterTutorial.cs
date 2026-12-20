namespace Mistgate.Domain.Progress;

/// <summary>A cleared tutorial group (TUTORIAL.TutorialGroupId).</summary>
public sealed class CharacterTutorial
{
    public long CharacterId { get; set; }
    public int TutorialGroupId { get; set; }
    public DateTime ClearedAt { get; set; } = DateTime.UtcNow;
}
