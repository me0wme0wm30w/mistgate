using Mistgate.Domain.Trade;
using Mistgate.Game;
using Mistgate.Game.Trade;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Trade.Trade;

/// <summary>
/// CLIENT_TRADE_SEARCH_SALES_DETAIL_LIST -> TRADE_CLIENT_SEARCH_SALES_DETAIL_LIST {every listing of the item, cheapest
/// first}
/// + _END.
/// </summary>
[Packet(PacketType.ClientTradeSearchSalesDetailList)]
public sealed class SearchSalesDetailListHandler(TradeService trade)
    : PacketHandler<CLIENT_TRADE_SEARCH_SALES_DETAIL_LIST>
{
    private const int ListingsPerPacket = 50;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_TRADE_SEARCH_SALES_DETAIL_LIST req)
    {
        var onSale = await trade.OnSaleAsync([(int)req.ItemTid], req.SmeltingMin, req.SmeltingMax);
        var cheapestFirst = onSale
            .OrderBy(listing => listing.Price / (double)Math.Max(1, listing.StackCount))
            .ToList();

        // An empty result still sends one (empty) page before the end marker.
        foreach (var chunk in cheapestFirst.Chunk(ListingsPerPacket).DefaultIfEmpty([]))
        {
            var reply = new TRADE_CLIENT_SEARCH_SALES_DETAIL_LIST();
            reply.SalesDetailList.AddRange(chunk.Select(ToDetail));
            await ctx.SendAsync(PacketType.TradeClientSearchSalesDetailList, reply);
        }

        await ctx.SendAsync(
            PacketType.TradeClientSearchSalesDetailListEnd,
            new TRADE_CLIENT_SEARCH_SALES_DETAIL_LIST_END());
    }

    private static _trade_sales_detail_data ToDetail(TradeListing listing) =>
        new()
        {
            TradeItemData = TradeService.Detail(listing),
            CostInfo = TradeService.Cost(listing),
            EndTime = UnixTime.Seconds(listing.ExpiresAt),
        };
}
