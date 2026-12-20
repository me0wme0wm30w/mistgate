using Mistgate.Game.Shops;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Shop;

/// <summary>
/// CLIENT_GAME_BUY_ITEM {ShopId, ShopItemId, ShopItemCount} -> SHOP_ITEM exchange (pay NeedCost, grant ResultItem) ->
/// GAME_CLIENT_BUY_ITEM.
/// </summary>
[Packet(PacketType.ClientGameBuyItem)]
public sealed class BuyItemHandler(ShopItemExchangeService exchange) : PacketHandler<CLIENT_GAME_BUY_ITEM>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_BUY_ITEM req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        var count = (int)Math.Max(1, req.ShopItemCount);
        var (result, bag) = await exchange.BuyShopItemAsync(characterId, req.ShopItemId, count);

        var reply = new GAME_CLIENT_BUY_ITEM { UseInvenCount = result == 0 ? bag.Items.Count : 0 };
        reply.CostInfo.AddRange(bag.CostInfos);
        reply.UpdateStackItems.AddRange(bag.StackViews);
        reply.UpdateItems.AddRange(bag.ItemViews);

        await ctx.SendAsync(PacketType.GameClientBuyItem, reply);
    }
}
