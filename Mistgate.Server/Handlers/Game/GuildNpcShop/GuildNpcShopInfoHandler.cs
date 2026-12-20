using Mistgate.Game;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.GuildNpcShop;

/// <summary>
/// CLIENT_GAME_GUILD_NPC_SHOP_INFO (60376) -> GAME_CLIENT_GUILD_NPC_SHOP_INFO. Current sale, remaining goods and income.
/// </summary>
[Packet(PacketType.ClientGameGuildNpcShopInfo)]
public sealed class GuildNpcShopInfoHandler(GuildService guilds, GuildNpcShopService shop)
    : PacketHandler<CLIENT_GAME_GUILD_NPC_SHOP_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GUILD_NPC_SHOP_INFO req)
    {
        var reply = new GAME_CLIENT_GUILD_NPC_SHOP_INFO();

        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, _))
        {
            reply.Result = GuildService.ErrorCode(PacketError.GuildNotMember);
        }
        else
        {
            shop.Expire(guild);
            await guilds.SaveAsync();

            var isOpen = guild.ShopState == GuildNpcShopService.StateOpen;
            reply.SellGuildCostType = guild.ShopSellCostType == 0 ? shop.SellCostType : guild.ShopSellCostType;
            reply.SellGuildCostCount = guild.ShopSellCount;
            reply.SellGuildCostRemainCount = guild.ShopSellRemain;
            reply.SellPrice = guild.ShopSellPrice;
            reply.IncomeCost = new _cost_info { CostSubType = shop.BuyCostType, CurrentValue = guild.ShopIncome };
            reply.RemainTime = isOpen ? Math.Max(0, guild.ShopEndTime - UnixTime.Now) : 0;
            reply.GuildShopState = guild.ShopState;
        }

        await ctx.SendAsync(PacketType.GameClientGuildNpcShopInfo, reply);
    }
}
