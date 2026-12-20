using Mistgate.Game.Trade;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Trade.Trade;

/// <summary>
/// CLIENT_TRADE_SEARCH_BOOKMARK_LIST -> TRADE_CLIENT_SEARCH_BOOKMARK_LIST: summaries for the bookmarked items.
/// </summary>
[Packet(PacketType.ClientTradeSearchBookmarkList)]
public sealed class SearchBookmarkListHandler(TradeService trade) : PacketHandler<CLIENT_TRADE_SEARCH_BOOKMARK_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_TRADE_SEARCH_BOOKMARK_LIST req)
    {
        var itemIds = req.BookmarkItemList.ToList();
        var reply = new TRADE_CLIENT_SEARCH_BOOKMARK_LIST();

        if (itemIds.Count > 0)
        {
            var listings = await trade.OnSaleAsync(itemIds, req.SmeltingMin, req.SmeltingMax);
            reply.SalesList.AddRange(TradeService.Summaries(listings));
        }

        await ctx.SendAsync(PacketType.TradeClientSearchBookmarkList, reply);
    }
}
