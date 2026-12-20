namespace Mistgate.Domain.Characters;

/// <summary>
/// A class phase the character has unlocked (CLASS_PHASE.PhaseClass); the character can switch to it.
/// </summary>
public sealed class CharacterPhase
{
    public long CharacterId { get; set; }
    public int PhaseClass { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
