namespace Mistgate.Domain.Force;

/// <summary>Level of one blood slot (1..4) of a force panel (CHARACTER_FORCE_BLOOD).</summary>
public sealed class CharacterForceBlood
{
    public long CharacterId { get; set; }
    public int ForceId { get; set; }
    public int BloodSlotId { get; set; }
    public int Level { get; set; }
}
