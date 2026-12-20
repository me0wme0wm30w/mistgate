using Mistgate.Game.Shops;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Shop;

/// <summary>
/// CLIENT_GAME_UI_SHOP_BUYITEM {GoodsId, BuyCount} (no dedicated reply) -> buys like UI_SHOP_BUY and pushes
/// GAME_CLIENT_UI_SHOP_BUY with the result.
/// </summary>
[Packet(PacketType.ClientGameUiShopBuyitem)]
public sealed class UiShopBuyitemHandler(UiShopService uiShop) : PacketHandler<CLIENT_GAME_UI_SHOP_BUYITEM>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_UI_SHOP_BUYITEM req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        var count = Math.Max(1, req.BuyCount);
        var (result, bag, period) = await uiShop.BuyUiAsync(characterId, req.GoodsId, count);

        var reply = new GAME_CLIENT_UI_SHOP_BUY
        {
            Result = (uint)result,
            BuyId = req.GoodsId,
            BuyCount = req.BuyCount,
            PeriodGoodsInfo = period,
        };
        reply.CostInfo.AddRange(bag.CostInfos);
        reply.UpdateItems.AddRange(bag.ItemViews);

        await ctx.SendAsync(PacketType.GameClientUiShopBuy, reply);
    }
}
