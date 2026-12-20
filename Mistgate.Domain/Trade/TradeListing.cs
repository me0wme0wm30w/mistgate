namespace Mistgate.Domain.Trade;

/// <summary>
/// An exchange (marketplace) listing. The item is taken out of the seller's inventory on register and its
/// state is snapshotted here; it is recreated in the buyer's (or, on cancel, the seller's) inventory.
/// </summary>
public sealed class TradeListing
{
    public long Id { get; set; }
    public long SellerId { get; set; }
    public long? BuyerId { get; set; }

    /// <summary>Original item uid in the seller's inventory.</summary>
    public long ItemUid { get; set; }

    public int ItemIndex { get; set; }
    public int StackCount { get; set; } = 1;
    public int SmeltingLevel { get; set; }
    public int Durability { get; set; }
    public int TranceStep { get; set; }
    public int RefineStep { get; set; }
    public int Level { get; set; }
    public int Exp { get; set; }
    public int HoleCount { get; set; }
    public int AcquisitionPath { get; set; }
    public int AcquisitionPathValue { get; set; }

    /// <summary>Random options as "type:value;type:value".</summary>
    public string Options { get; set; } = "";

    public int CostType { get; set; }

    /// <summary>Total price for the whole stack.</summary>
    public long Price { get; set; }

    public TradeListingState State { get; set; }
    public DateTime RegisteredAt { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAt { get; set; } = DateTime.UtcNow.AddDays(3);
    public DateTime? SoldAt { get; set; }
}
