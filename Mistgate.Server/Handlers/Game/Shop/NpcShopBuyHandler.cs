using Mistgate.Game.Shops;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Shop;

/// <summary>
/// CLIENT_GAME_NPC_SHOP_BUY {ShopId, GoodsId, GoodsCount} -> limit check, pay, grant -> GAME_CLIENT_NPC_SHOP_BUY.
/// </summary>
[Packet(PacketType.ClientGameNpcShopBuy)]
public sealed class NpcShopBuyHandler(ShopService shop) : PacketHandler<CLIENT_GAME_NPC_SHOP_BUY>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_NPC_SHOP_BUY req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        var count = (int)Math.Max(1, req.GoodsCount);
        var (result, bag) = await shop.BuyNpcAsync(characterId, req.ShopId, req.GoodsId, count);

        var reply = new GAME_CLIENT_NPC_SHOP_BUY { Result = result };
        reply.MoneyInfo.AddRange(bag.CostInfos);
        reply.UpdateStackItems.AddRange(bag.StackViews);
        reply.UpdateItems.AddRange(bag.ItemViews);

        await ctx.SendAsync(PacketType.GameClientNpcShopBuy, reply);
    }
}
