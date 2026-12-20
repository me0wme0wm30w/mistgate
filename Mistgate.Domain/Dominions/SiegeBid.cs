namespace Mistgate.Domain.Dominions;

/// <summary>A guild's bid in a siege auction.</summary>
public sealed class SiegeBid
{
    public int SiegeTid { get; set; }
    public long GuildId { get; set; }
    public long Value { get; set; }
    public DateTime BidAt { get; set; } = DateTime.UtcNow;
}
