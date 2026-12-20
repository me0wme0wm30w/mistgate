using Mistgate.Game;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.GuildNpcShop;

/// <summary>
/// CLIENT_GAME_GUILD_NPC_SHOP_RE_OPEN (60379) -> GAME_CLIENT_GUILD_NPC_SHOP_RE_OPEN. Re-list the previous sale (same count
/// and price) for another day, at GuildNpcShopReopenRate percent of the original goods.
/// </summary>
[Packet(PacketType.ClientGameGuildNpcShopReOpen)]
public sealed class GuildNpcShopReOpenHandler(GuildService guilds, GuildNpcShopService shop)
    : PacketHandler<CLIENT_GAME_GUILD_NPC_SHOP_RE_OPEN>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GUILD_NPC_SHOP_RE_OPEN req)
    {
        var reply = new GAME_CLIENT_GUILD_NPC_SHOP_RE_OPEN { Result = await ReOpen(ctx) };

        await ctx.SendAsync(PacketType.GameClientGuildNpcShopReOpen, reply);
    }

    private async Task<int> ReOpen(PacketContext ctx)
    {
        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var member))
        {
            return GuildService.ErrorCode(PacketError.GuildNotMember);
        }

        shop.Expire(guild);
        var count = guild.ShopSellCount * guilds.Info("GuildNpcShopReopenRate", 100) / 100;

        if (!guilds.Can(member, "Can_Inventory"))
        {
            return GuildService.ErrorCode(PacketError.GuildNotAuthority);
        }

        if (guild.ShopState == GuildNpcShopService.StateOpen)
        {
            return GuildService.ErrorCode(PacketError.GuildNpcShopAlreadyOpen);
        }

        if (guild.ShopState == GuildNpcShopService.StateNone || count <= 0)
        {
            return GuildService.ErrorCode(PacketError.GuildNpcShopEmpty);
        }

        await shop.ReturnUnsoldAsync(guild);
        var result = await RelistAsync(guild, count);
        await guilds.SaveAsync();

        if (result == 0)
        {
            await shop.NotifyAsync(guild, reopen: true);
        }

        return result;
    }

    private async Task<int> RelistAsync(Domain.Guilds.Guild guild, int count)
    {
        if (await guilds.AddCurrencyAsync(guild.Id, shop.SellCostType, -count) is null)
        {
            return GuildService.ErrorCode(PacketError.GuildNpcShopNotEnhoughSellGoods);
        }

        guild.ShopState = GuildNpcShopService.StateOpen;
        guild.ShopSellCount = count;
        guild.ShopSellRemain = count;
        guild.ShopEndTime = UnixTime.Now + GuildNpcShopService.SaleSeconds;

        return 0;
    }
}
