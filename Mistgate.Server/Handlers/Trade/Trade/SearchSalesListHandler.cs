using Mistgate.Game.Trade;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Trade.Trade;

/// <summary>
/// CLIENT_TRADE_SEARCH_SALES_LIST -> TRADE_CLIENT_SEARCH_SALES_LIST {per-item summaries of the category} + _END.
/// </summary>
[Packet(PacketType.ClientTradeSearchSalesList)]
public sealed class SearchSalesListHandler(TradeService trade) : PacketHandler<CLIENT_TRADE_SEARCH_SALES_LIST>
{
    private const int SummariesPerPacket = 100;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_TRADE_SEARCH_SALES_LIST req)
    {
        var listings = await trade.InCategoryAsync(req.TradeCategory, req.SmeltingMin, req.SmeltingMax);
        var summaries = TradeService.Summaries(listings);

        // An empty result still sends one (empty) page before the end marker.
        foreach (var chunk in summaries.Chunk(SummariesPerPacket).DefaultIfEmpty([]))
        {
            var reply = new TRADE_CLIENT_SEARCH_SALES_LIST();
            reply.SalesList.AddRange(chunk);
            await ctx.SendAsync(PacketType.TradeClientSearchSalesList, reply);
        }

        await ctx.SendAsync(PacketType.TradeClientSearchSalesListEnd, new TRADE_CLIENT_SEARCH_SALES_LIST_END());
    }
}
