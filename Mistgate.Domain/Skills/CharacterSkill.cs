namespace Mistgate.Domain.Skills;

/// <summary>
/// A learned skill (_character_skill {SkillIndex, SkillLevel}). SkillIndex refers to the SKILL table.
/// </summary>
public sealed class CharacterSkill
{
    public long CharacterId { get; set; }
    public int SkillIndex { get; set; }
    public int SkillLevel { get; set; } = 1;

    /// <summary>Position in the skill deck, or null when not slotted.</summary>
    public int? DeckSlot { get; set; }
}
