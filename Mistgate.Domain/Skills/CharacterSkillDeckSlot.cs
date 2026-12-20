namespace Mistgate.Domain.Skills;

/// <summary>A skill placed in a skill deck slot (_character_skill_deck {deckId, slotId, skillId}).</summary>
public sealed class CharacterSkillDeckSlot
{
    public long CharacterId { get; set; }
    public int DeckId { get; set; }
    public int SlotId { get; set; }
    public int SkillId { get; set; }
}
