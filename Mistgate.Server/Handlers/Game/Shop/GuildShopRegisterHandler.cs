using Mistgate.Game.Rewards;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Shop;

/// <summary>
/// CLIENT_GAME_GUILD_SHOP_REGISTER {RegisterGoods} -> pays the GUILD_SHOP registration cost ->
/// GAME_CLIENT_GUILD_SHOP_REGISTER.
/// </summary>
[Packet(PacketType.ClientGameGuildShopRegister)]
public sealed class GuildShopRegisterHandler(RewardService rewards, GameTables data)
    : PacketHandler<CLIENT_GAME_GUILD_SHOP_REGISTER>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GUILD_SHOP_REGISTER req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        var goods = req.RegisterGoods ?? new _guild_goods_info();
        var result = await RegisterAsync(characterId, goods);

        var reply = new GAME_CLIENT_GUILD_SHOP_REGISTER { Result = result, RegisteredGoods = goods };
        await ctx.SendAsync(PacketType.GameClientGuildShopRegister, reply);
    }

    private async Task<int> RegisterAsync(long characterId, _guild_goods_info goods)
    {
        var row = data.Table("GUILD_SHOP").Find("GuildShopId", goods.GoodsIndex);
        if (row is null)
        {
            return (int)PacketError.ShopNotBuyId;
        }

        var costType = row.Long("GuildShopItemRegCostTypeSub");
        var costAmount = row.Long("GuildShopItemRegCostValue") * Math.Max(1, goods.GoodsCount);

        if (!await rewards.SpendAsync(characterId, costType, costAmount, new RewardBag()))
        {
            return (int)PacketError.ShopSmallCostValue;
        }

        await rewards.SaveAsync();

        return 0;
    }
}
