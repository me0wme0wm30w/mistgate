namespace Mistgate.Domain.Guilds;

/// <summary>One donation by a member (daily/weekly totals and limits are computed from these).</summary>
public sealed class GuildDonationLog
{
    public long Id { get; set; }
    public long GuildId { get; set; }
    public long CharacterId { get; set; }
    public int CostType { get; set; }
    public long Amount { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
