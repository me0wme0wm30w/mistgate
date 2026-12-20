using Mistgate.Game.Shops;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Shop;

/// <summary>
/// CLIENT_GAME_UI_SHOP_BUY {BuyId, BuyCount} -> UI_SHOP_GOODS purchase (cash goods are free) ->
/// GAME_CLIENT_UI_SHOP_BUY.
/// </summary>
[Packet(PacketType.ClientGameUiShopBuy)]
public sealed class UiShopBuyHandler(UiShopService uiShop) : PacketHandler<CLIENT_GAME_UI_SHOP_BUY>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_UI_SHOP_BUY req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        var count = Math.Max(1, req.BuyCount);
        var (result, bag, period) = await uiShop.BuyUiAsync(characterId, req.BuyId, count);

        var reply = new GAME_CLIENT_UI_SHOP_BUY
        {
            Result = (uint)result,
            BuyId = req.BuyId,
            BuyCount = req.BuyCount,
            PeriodGoodsInfo = period,
        };
        reply.CostInfo.AddRange(bag.CostInfos);
        reply.UpdateItems.AddRange(bag.ItemViews);

        await ctx.SendAsync(PacketType.GameClientUiShopBuy, reply);
    }
}
