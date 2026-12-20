using Mistgate.Domain.Trade;
using Mistgate.Game.Items;
using Mistgate.Protocol;

namespace Mistgate.Game.Trade;

/// <summary>Builds the exchange packet views of a <see cref="TradeListing"/>.</summary>
internal static class TradeListingViews
{
    public static double UnitPrice(TradeListing listing) => listing.Price / (double)Math.Max(1, listing.StackCount);

    public static _cost_info Cost(TradeListing listing)
    {
        return new _cost_info { CostSubType = listing.CostType, CurrentValue = listing.Price };
    }

    public static _trade_item_detail Detail(TradeListing listing)
    {
        var detail = new _trade_item_detail
        {
            TradeUid = (ulong)listing.Id,
            ItemUid = (ulong)listing.ItemUid,
            ItemTid = (uint)listing.ItemIndex,
            SmeltingLevel = (uint)listing.SmeltingLevel,
            StackCount = listing.StackCount,
            TranceStep = listing.TranceStep,
            AcquisitionPath = listing.AcquisitionPath,
            AcquisitionPathValue = listing.AcquisitionPathValue,
            RefineStep = listing.RefineStep,
            ItemLevel = listing.Level,
            ItemExp = listing.Exp,
            HoleCount = listing.HoleCount,
            SerialNumber = "",
            Limited = "",
        };

        var options = ItemOpsService.DecodeOptions(listing.Options)
            .Select((option, slot) => new ItemOptionInfo
            {
                Type = (uint)option.Type,
                Value = (uint)option.Value,
                Slot = (uint)slot,
            });
        detail.RandomOptionList.AddRange(options);

        return detail;
    }

    public static _trade_register_data Register(TradeListing listing, TradeListingState effectiveState)
    {
        return new _trade_register_data
        {
            TradeUid = (ulong)listing.Id,
            ItemUid = (ulong)listing.ItemUid,
            State = (int)effectiveState,
            ItemTid = (uint)listing.ItemIndex,
            SmeltingLevel = (uint)listing.SmeltingLevel,
            StatckCount = listing.StackCount,
            EndTime = UnixTime.Seconds(listing.ExpiresAt),
            CostInfo = Cost(listing),
            CalculateValue = listing.State == TradeListingState.Sold ? listing.Price : 0,
            TranceStep = listing.TranceStep,
            RefineStep = listing.RefineStep,
            ItemLevel = listing.Level,
            ItemExp = listing.Exp,
            HoleCount = listing.HoleCount,
        };
    }

    /// <summary>One line of the search result: the item, its cheapest listing by unit price and how many are listed.</summary>
    public static _trade_sales_data Summary(IGrouping<int, TradeListing> listingsOfItem)
    {
        var cheapest = listingsOfItem.OrderBy(UnitPrice).First();

        return new _trade_sales_data
        {
            ItemTid = (uint)listingsOfItem.Key,
            MinimumCost = Cost(cheapest),
            ListCount = listingsOfItem.Count(),
            OneitemMinimumCost = (float)UnitPrice(cheapest),
        };
    }
}
