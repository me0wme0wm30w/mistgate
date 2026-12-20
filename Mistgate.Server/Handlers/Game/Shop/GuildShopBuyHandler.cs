using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Shop;

/// <summary>
/// CLIENT_GAME_GUILD_SHOP_BUY {BuyGoods} -> GUILD_SHOP purchase with buy limit -> GAME_CLIENT_GUILD_SHOP_BUY.
/// </summary>
[Packet(PacketType.ClientGameGuildShopBuy)]
public sealed class GuildShopBuyHandler(GuildShopService guildShop) : PacketHandler<CLIENT_GAME_GUILD_SHOP_BUY>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GUILD_SHOP_BUY req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        var goods = req.BuyGoods ?? new _guild_goods_info();
        var count = Math.Max(1, goods.GoodsCount);
        var (result, bag, limit) = await guildShop.BuyGuildShopAsync(characterId, goods.GoodsIndex, count);

        var reply = new GAME_CLIENT_GUILD_SHOP_BUY { Result = result, ShopGoods = goods };
        reply.UpdateCostInfos.AddRange(bag.CostInfos);
        reply.UpdateItems.AddRange(bag.ItemViews);

        if (limit is not null)
        {
            reply.LimitData = GuildShopService.GuildLimit(limit);
        }

        await ctx.SendAsync(PacketType.GameClientGuildShopBuy, reply);
    }
}
