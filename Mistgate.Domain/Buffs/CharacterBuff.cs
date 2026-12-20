namespace Mistgate.Domain.Buffs;

/// <summary>
/// A buff kept across logout (BUFF.KeepType_LogOut = 1: item elixirs, remedies, PK protection, death penalties...).
/// Real-time buffs (BUFF.TimeType 0) keep their absolute <see cref="EndsAt"/>; play-time buffs (TimeType 1) store the
/// <see cref="RemainingMs"/> they had when the character left. Neither set = infinite. Written by the buff registry.
/// </summary>
public sealed class CharacterBuff
{
    public long CharacterId { get; set; }
    public int BuffId { get; set; }
    public int Level { get; set; } = 1;
    public int StackCount { get; set; } = 1;
    public DateTime? EndsAt { get; set; }
    public long? RemainingMs { get; set; }
    public int OwnerType { get; set; }
    public long OwnerUid { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
