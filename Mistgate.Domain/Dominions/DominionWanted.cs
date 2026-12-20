namespace Mistgate.Domain.Dominions;

/// <summary>A wanted target declared by a dominion owner (GUILD_DOMINION_PK_GRADE).</summary>
public sealed class DominionWanted
{
    public long TargetCharacterId { get; set; }
    public int DominionPkTid { get; set; }
    public long GuildId { get; set; }
    public DateTime StartAt { get; set; } = DateTime.UtcNow;
    public DateTime EndAt { get; set; }
}
