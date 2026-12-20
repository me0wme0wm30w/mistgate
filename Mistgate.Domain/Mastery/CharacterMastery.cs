namespace Mistgate.Domain.Mastery;

/// <summary>Mastery slot progress (CHARACTER_MASTERY_SLOT.SlotID, CHARACTER_MASTERY.MasteryCount).</summary>
public sealed class CharacterMastery
{
    public long CharacterId { get; set; }
    public int SlotIndex { get; set; }
    public int MasteryCount { get; set; }
}
