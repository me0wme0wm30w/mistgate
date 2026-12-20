namespace Mistgate.Domain.Guilds;

/// <summary>Guild-owned cost balance (guild funds, e.g. CostSubType 91..94).</summary>
public sealed class GuildCurrency
{
    public long GuildId { get; set; }
    public int CostType { get; set; }
    public long Amount { get; set; }
}
