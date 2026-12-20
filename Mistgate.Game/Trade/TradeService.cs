using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Items;
using Mistgate.Domain.Trade;
using Mistgate.Game.Characters;
using Mistgate.Game.Items;
using Mistgate.GameData;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Trade;

/// <summary>
/// The exchange (player marketplace): listings are persisted in <see cref="TradeListing"/>. Registering removes the
/// item from the seller's inventory, buying recreates it for the buyer, the seller collects the proceeds with
/// CALCULATE, and cancelling returns the item. Prices are in an exchange currency (<see cref="TradeCurrencyPolicy"/>).
/// </summary>
public sealed class TradeService(
    GameDbContext db,
    GameTables data,
    InventoryService inventory,
    PresenceService presence,
    TradeLockRegistry gate)
{
    public const int MaxListingsPerCharacter = 30;
    public static readonly TimeSpan ListingLifetime = TimeSpan.FromDays(3);

    private const int LogLength = 50;
    private const int TradableType = 1;

    private DbSet<TradeListing> Listings => db.Set<TradeListing>();

    public static _trade_item_detail Detail(TradeListing listing) => TradeListingViews.Detail(listing);

    public static _cost_info Cost(TradeListing listing) => TradeListingViews.Cost(listing);

    public static _trade_register_data Register(TradeListing listing) =>
        TradeListingViews.Register(listing, EffectiveState(listing));

    public static TradeListingState EffectiveState(TradeListing listing)
    {
        var expired = listing.State == TradeListingState.OnSale && listing.ExpiresAt <= DateTime.UtcNow;

        return expired ? TradeListingState.Expired : listing.State;
    }

    public Task<TradeListing?> FindAsync(long tradeUid) => Listings.FirstOrDefaultAsync(t => t.Id == tradeUid);

    /// <summary>Listings currently for sale, filtered by item ids (null = any) and smelting range (max 0 = any).</summary>
    public async Task<List<TradeListing>> OnSaleAsync(IReadOnlyCollection<int>? itemIds, int smeltMin, int smeltMax)
    {
        var now = DateTime.UtcNow;

        var query = Listings
            .AsNoTracking()
            .Where(t => t.State == TradeListingState.OnSale && t.ExpiresAt > now && t.SmeltingLevel >= smeltMin);

        if (smeltMax > 0)
        {
            query = query.Where(t => t.SmeltingLevel <= smeltMax);
        }

        if (itemIds is not null)
        {
            query = query.Where(t => itemIds.Contains(t.ItemIndex));
        }

        return await query.ToListAsync();
    }

    /// <summary>Listings for sale in a TRADE_MENU category (TradeId; categories without an ItemType filter match everything).</summary>
    public async Task<List<TradeListing>> InCategoryAsync(int tradeCategory, int smeltMin, int smeltMax)
    {
        var onSale = await OnSaleAsync(null, smeltMin, smeltMax);

        var menu = data.Table("TRADE_MENU").Find("TradeId", tradeCategory);
        var filter = TradeItemTypeFilter.Parse(menu?["ItemType"] ?? "");
        if (filter.MatchesEverything)
        {
            return onSale;
        }

        return onSale
            .Where(t => inventory.Def(t.ItemIndex) is { } itemRow && filter.Matches(itemRow))
            .ToList();
    }

    public static List<_trade_sales_data> Summaries(IEnumerable<TradeListing> listings)
    {
        return listings
            .GroupBy(t => t.ItemIndex)
            .Select(TradeListingViews.Summary)
            .OrderBy(summary => summary.ItemTid)
            .ToList();
    }

    public Task<List<TradeListing>> MineAsync(long me)
    {
        return Listings
            .AsNoTracking()
            .Where(t => t.SellerId == me
                && (t.State == TradeListingState.OnSale || t.State == TradeListingState.Sold))
            .OrderByDescending(t => t.RegisteredAt)
            .ToListAsync();
    }

    public Task<List<TradeListing>> SalesLogAsync(long me)
    {
        return Listings
            .AsNoTracking()
            .Where(t => t.SellerId == me
                && (t.State == TradeListingState.Sold || t.State == TradeListingState.Calculated))
            .OrderByDescending(t => t.SoldAt)
            .Take(LogLength)
            .ToListAsync();
    }

    public Task<List<TradeListing>> PurchaseLogAsync(long me)
    {
        return Listings
            .AsNoTracking()
            .Where(t => t.BuyerId == me)
            .OrderByDescending(t => t.SoldAt)
            .Take(LogLength)
            .ToListAsync();
    }

    /// <summary>Average unit price of sales in the last 7 days and of yesterday (UTC), with the cost type used.</summary>
    public async Task<(int CostType, double Avg, double Yesterday)> AveragePriceAsync(int itemIndex)
    {
        var since = DateTime.UtcNow.AddDays(-7);
        var sold = await Listings
            .AsNoTracking()
            .Where(t => t.ItemIndex == itemIndex && t.SoldAt != null && t.SoldAt > since)
            .ToListAsync();

        if (sold.Count == 0)
        {
            return (0, 0, 0);
        }

        var costType = sold
            .GroupBy(t => t.CostType)
            .OrderByDescending(group => group.Count())
            .First()
            .Key;
        var sameCurrency = sold.Where(t => t.CostType == costType).ToList();

        var yesterday = DateTime.UtcNow.Date.AddDays(-1);
        var soldYesterday = sameCurrency
            .Where(t => t.SoldAt!.Value >= yesterday && t.SoldAt.Value < yesterday.AddDays(1))
            .ToList();

        var weekAverage = sameCurrency.Average(TradeListingViews.UnitPrice);
        var yesterdayAverage = soldYesterday.Count > 0 ? soldYesterday.Average(TradeListingViews.UnitPrice) : 0;

        return (costType, weekAverage, yesterdayAverage);
    }

    /// <summary>Put (part of) an inventory stack up for sale. Returns (result, remaining stack, listing).</summary>
    public Task<(int Result, _stack_item_info? Stack, TradeListing? Listing)> RegisterAsync(
        long me,
        long itemUid,
        int count,
        _cost_info? price)
    {
        return gate.RunAsync(() => RegisterLockedAsync(me, itemUid, count, price));
    }

    /// <summary>Buy a listing. Returns (result, buyer balance, granted item).</summary>
    public Task<(int Result, _cost_info? Balance, InventoryItem? Item, TradeListing? Listing)> PurchaseAsync(
        long me,
        long tradeUid)
    {
        return gate.RunAsync(() => PurchaseLockedAsync(me, tradeUid));
    }

    /// <summary>Take back unsold (on sale or expired) listings. Returns (result, items returned to the inventory).</summary>
    public Task<(int Result, List<InventoryItem> Items)> CancelAsync(long me, IEnumerable<ulong> tradeUids)
    {
        return gate.RunAsync(() => CancelLockedAsync(me, tradeUids));
    }

    /// <summary>Collect the proceeds of sold listings (all sold ones when the list is empty). Returns (result, balances).</summary>
    public Task<(int Result, List<_cost_info> Balances)> CalculateAsync(long me, IEnumerable<ulong> tradeUids)
    {
        return gate.RunAsync(() => CalculateLockedAsync(me, tradeUids));
    }

    private async Task<(int Result, _stack_item_info? Stack, TradeListing? Listing)> RegisterLockedAsync(
        long me,
        long itemUid,
        int count,
        _cost_info? price)
    {
        var item = await inventory.FindAsync(me, itemUid);

        var error = await RegisterErrorAsync(me, item, count, price);
        if (error != 0)
        {
            return (error, null, null);
        }

        var listing = TradeListingItems.NewListing(me, item!, count, price!);

        if (count == item!.StackCount)
        {
            item.StackCount = 0;
            inventory.Delete(item);
        }
        else
        {
            item.StackCount -= count;
        }

        Listings.Add(listing);
        await db.SaveChangesAsync();

        return (0, InventoryService.Stack(item), listing);
    }

    private async Task<int> RegisterErrorAsync(long me, InventoryItem? item, int count, _cost_info? price)
    {
        if (item is null)
        {
            return (int)PacketError.TradeNotExistRegisterItem;
        }

        var tradable = inventory.Def(item.ItemIndex)?.Int("TradeType") == TradableType;
        if (item.IsEquipped || item.IsLocked || !tradable)
        {
            return (int)PacketError.TradeCannotTradeItem;
        }

        if (item.PeriodEndTime != 0)
        {
            return (int)PacketError.TradeCannotUseTimeType;
        }

        if (count <= 0)
        {
            return (int)PacketError.TradeCannotRegisterStackCountZero;
        }

        if (count > item.StackCount)
        {
            return (int)PacketError.TradeSmallStackCount;
        }

        if (price is null || !TradeCurrencyPolicy.Allows(data, price.CostSubType))
        {
            return (int)PacketError.TradeWrongSellCostType;
        }

        if (price.CurrentValue <= 0)
        {
            return (int)PacketError.TradeCannotRegisterCostZero;
        }

        var openListings = await Listings.CountAsync(t => t.SellerId == me && t.State == TradeListingState.OnSale);
        if (openListings >= MaxListingsPerCharacter)
        {
            return (int)PacketError.TradeSmallInventory;
        }

        return 0;
    }

    private async Task<(int Result, _cost_info? Balance, InventoryItem? Item, TradeListing? Listing)> PurchaseLockedAsync(
        long me,
        long tradeUid)
    {
        var listing = await FindAsync(tradeUid);
        if (listing is null)
        {
            return ((int)PacketError.TradeNotExistRegisterData, null, null, null);
        }

        if (listing.SellerId == me)
        {
            return ((int)PacketError.TradeCannotPurchaseMyItem, null, null, null);
        }

        if (listing.State is TradeListingState.Sold or TradeListingState.Calculated)
        {
            return ((int)PacketError.TradeAlreadyPuchaseAnotherUser, null, null, null);
        }

        if (EffectiveState(listing) != TradeListingState.OnSale)
        {
            return ((int)PacketError.TradeSalesEndTradeItem, null, null, null);
        }

        if (!TradeCurrencyPolicy.Allows(data, listing.CostType))
        {
            return ((int)PacketError.TradeWrongSellCostType, null, null, null);
        }

        var balance = await inventory.AddCurrencyAsync(me, listing.CostType, -listing.Price);
        if (balance is null)
        {
            return ((int)PacketError.TradeSmallPurchaseCost, null, null, null);
        }

        var item = await RecreateAsync(me, listing, obtained: true);
        listing.State = TradeListingState.Sold;
        listing.BuyerId = me;
        listing.SoldAt = DateTime.UtcNow;
        await db.SaveChangesAsync();

        var notify = new GAME_CLIENT_PURCHASE_NOTIFY { TradeUid = (ulong)listing.Id };
        await presence.SendAsync(listing.SellerId, PacketType.GameClientPurchaseNotify, notify);

        return (0, balance, item, listing);
    }

    private async Task<(int Result, List<InventoryItem> Items)> CancelLockedAsync(long me, IEnumerable<ulong> tradeUids)
    {
        var ids = tradeUids.Select(uid => (long)uid).ToList();
        var listings = await Listings.Where(t => ids.Contains(t.Id)).ToListAsync();

        if (listings.Count == 0)
        {
            return ((int)PacketError.TradeNotExistRegisterData, []);
        }

        if (listings.Any(t => t.SellerId != me))
        {
            return ((int)PacketError.TradeCannotCancelOtherUser, []);
        }

        if (listings.Any(t => t.State != TradeListingState.OnSale))
        {
            return ((int)PacketError.TradeNotSalesTradeItem, []);
        }

        var items = new List<InventoryItem>();
        foreach (var listing in listings)
        {
            items.Add(await RecreateAsync(me, listing, obtained: false));
            listing.State = TradeListingState.Cancelled;
        }

        await db.SaveChangesAsync();

        return (0, items.Distinct().ToList());
    }

    private async Task<(int Result, List<_cost_info> Balances)> CalculateLockedAsync(long me, IEnumerable<ulong> tradeUids)
    {
        var ids = tradeUids.Select(uid => (long)uid).ToList();

        var query = Listings.Where(t => t.SellerId == me && t.State == TradeListingState.Sold);
        if (ids.Count > 0)
        {
            query = query.Where(t => ids.Contains(t.Id));
        }

        var listings = await query.ToListAsync();
        if (listings.Count == 0)
        {
            return ((int)PacketError.TradeWrongCalculateCostInfo, []);
        }

        var balances = new Dictionary<int, _cost_info>();
        foreach (var listing in listings)
        {
            var balance = await inventory.AddCurrencyAsync(me, listing.CostType, listing.Price);
            if (balance is not null)
            {
                balances[balance.CostSubType] = balance;
            }

            listing.State = TradeListingState.Calculated;
        }

        await db.SaveChangesAsync();

        return (0, balances.Values.ToList());
    }

    /// <summary>
    /// The listed item back in a bag: bought (<paramref name="obtained"/>, an item obtained) or taken back by its seller
    /// (not obtained again).
    /// </summary>
    private async Task<InventoryItem> RecreateAsync(long ownerId, TradeListing listing, bool obtained)
    {
        var item = await inventory.AddItemAsync(ownerId, listing.ItemIndex, listing.StackCount, obtained: obtained);

        var isNewInstance = item.StackCount == listing.StackCount && item.Id == 0;
        if (isNewInstance)
        {
            TradeListingItems.RestoreOnto(item, listing);
        }

        return item;
    }
}
