namespace Mistgate.Domain.Progress;

/// <summary>
/// Reputation points awarded straight to a fame quest (FAME_QUEST.FameQuestId), on top of the score the quest's play
/// counter earns; a defeated bounty target's points are kept here.
/// </summary>
public sealed class CharacterFameScore
{
    public long CharacterId { get; set; }
    public int FameQuestId { get; set; }
    public long Score { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
