using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.GuildNpcShop;

/// <summary>
/// CLIENT_GAME_GUILD_NPC_SHOP_TAKE_OUT (60380) -> GAME_CLIENT_GUILD_NPC_SHOP_TAKE_OUT. Move the sale income into the guild
/// funds.
/// </summary>
[Packet(PacketType.ClientGameGuildNpcShopTakeOut)]
public sealed class GuildNpcShopTakeOutHandler(GuildService guilds, GuildNpcShopService shop)
    : PacketHandler<CLIENT_GAME_GUILD_NPC_SHOP_TAKE_OUT>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GUILD_NPC_SHOP_TAKE_OUT req)
    {
        var reply = new GAME_CLIENT_GUILD_NPC_SHOP_TAKE_OUT { Result = await TakeOut(ctx) };

        await ctx.SendAsync(PacketType.GameClientGuildNpcShopTakeOut, reply);
    }

    private async Task<int> TakeOut(PacketContext ctx)
    {
        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var member))
        {
            return GuildService.ErrorCode(PacketError.GuildNotMember);
        }

        if (!guilds.Can(member, "Can_Inventory"))
        {
            return GuildService.ErrorCode(PacketError.GuildNotAuthority);
        }

        if (guild.ShopIncome <= 0)
        {
            return GuildService.ErrorCode(PacketError.GuildNpcShopEmpty);
        }

        var income = guild.ShopIncome;
        await guilds.AddCurrencyAsync(guild.Id, shop.SaveCostType, income);
        guilds.History(
            guild.Id,
            GuildService.HistoryCostExchange,
            member.CharacterId,
            "",
            income,
            shop.SaveCostType,
            income);
        guild.ShopIncome = 0;
        await guilds.SaveAsync();

        return 0;
    }
}
