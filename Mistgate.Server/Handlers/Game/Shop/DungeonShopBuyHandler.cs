using Mistgate.Game.Shops;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Shop;

/// <summary>
/// CLIENT_GAME_DUNGEON_SHOP_BUY {ShopGroupId, ShopId, BuyCount} -> DUNGEON_SHOP purchase ->
/// GAME_CLIENT_DUNGEON_SHOP_BUY.
/// </summary>
[Packet(PacketType.ClientGameDungeonShopBuy)]
public sealed class DungeonShopBuyHandler(DungeonShopService dungeonShop) : PacketHandler<CLIENT_GAME_DUNGEON_SHOP_BUY>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_DUNGEON_SHOP_BUY req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        var count = Math.Max(1, req.BuyCount);
        var (result, bag) = await dungeonShop.BuyDungeonShopAsync(characterId, req.ShopGroupId, req.ShopId, count);

        var reply = new GAME_CLIENT_DUNGEON_SHOP_BUY { Result = result };
        reply.MoneyInfo.AddRange(bag.CostInfos);
        reply.UpdateItems.AddRange(bag.ItemViews);

        await ctx.SendAsync(PacketType.GameClientDungeonShopBuy, reply);
    }
}
