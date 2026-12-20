namespace Mistgate.Domain.Dominions;

/// <summary>Dominion storage / tax balance per cost type.</summary>
public sealed class DominionCurrency
{
    public int DominionId { get; set; }
    public int CostType { get; set; }
    public long Amount { get; set; }

    /// <summary>Total amount given out to guilds (storage_guild_give_cost_info).</summary>
    public long GivenToGuilds { get; set; }
}
