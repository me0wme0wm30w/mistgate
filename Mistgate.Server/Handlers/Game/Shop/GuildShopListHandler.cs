using Mistgate.Game.Guilds;
using Mistgate.Game.Rewards;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Shop;

/// <summary>
/// CLIENT_GAME_GUILD_SHOP_LIST -> GAME_CLIENT_GUILD_SHOP_LIST: GUILD_SHOP goods, unlocked dominions, own purchase
/// counts.
/// </summary>
[Packet(PacketType.ClientGameGuildShopList)]
public sealed class GuildShopListHandler(GuildShopService guildShop) : PacketHandler<CLIENT_GAME_GUILD_SHOP_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GUILD_SHOP_LIST req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        var goods = guildShop.GuildGoods.Select(row => new _guild_goods_info
        {
            GoodsIndex = row.Int("GuildShopId"),
            GoodsCount = Math.Max(1, row.Int("GuildShopItemCnt")),
        });

        var unlockDominions = guildShop.GuildGoods
            .SelectMany(row => RewardService.Longs(row, "GuildShopItemUnLockDominionId"))
            .Where(dominionId => dominionId > 0)
            .Select(dominionId => (int)dominionId)
            .Distinct();

        var reply = new GAME_CLIENT_GUILD_SHOP_LIST { Result = 0 };
        reply.GoodsList.AddRange(goods);
        reply.DominionList.AddRange(unlockDominions);
        reply.LimitList.AddRange(await guildShop.GuildLimitsAsync(characterId));

        await ctx.SendAsync(PacketType.GameClientGuildShopList, reply);
    }
}
