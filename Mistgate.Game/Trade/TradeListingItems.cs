using Mistgate.Domain.Items;
using Mistgate.Domain.Trade;
using Mistgate.Game.Items;
using Mistgate.Protocol;

namespace Mistgate.Game.Trade;

/// <summary>Copies an item's state into a new listing and back onto the item recreated from it.</summary>
internal static class TradeListingItems
{
    public static TradeListing NewListing(long sellerId, InventoryItem item, int count, _cost_info price)
    {
        return new TradeListing
        {
            SellerId = sellerId,
            ItemUid = item.Id,
            ItemIndex = item.ItemIndex,
            StackCount = count,
            SmeltingLevel = item.SmeltingLevel,
            Durability = item.Durability,
            TranceStep = item.TranceStep,
            RefineStep = item.RefineStep,
            Level = item.Level,
            Exp = item.Exp,
            HoleCount = item.HoleCount,
            AcquisitionPath = item.AcquisitionPath,
            AcquisitionPathValue = item.AcquisitionPathValue,
            Options = ItemOpsService.EncodeOptions(item.RandomOptions),
            CostType = price.CostSubType,
            Price = price.CurrentValue,
            ExpiresAt = DateTime.UtcNow + TradeService.ListingLifetime,
        };
    }

    public static void RestoreOnto(InventoryItem item, TradeListing listing)
    {
        item.SmeltingLevel = listing.SmeltingLevel;
        item.Durability = listing.Durability;
        item.TranceStep = listing.TranceStep;
        item.RefineStep = listing.RefineStep;
        item.Level = listing.Level;
        item.Exp = listing.Exp;
        item.HoleCount = listing.HoleCount;
        item.AcquisitionPath = listing.AcquisitionPath;
        item.AcquisitionPathValue = listing.AcquisitionPathValue;
        item.RandomOptions = ItemOpsService.DecodeOptions(listing.Options);
    }
}
