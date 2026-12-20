using Mistgate.Game;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.GuildNpcShop;

/// <summary>
/// CLIENT_GAME_GUILD_NPC_SHOP_OPEN (60377) -> GAME_CLIENT_GUILD_NPC_SHOP_OPEN. Start a sale of sell_count guild goods at
/// sell_price (bounds from GUILD_INFO); requires an owned dominion and moves the goods out of the guild funds.
/// </summary>
[Packet(PacketType.ClientGameGuildNpcShopOpen)]
public sealed class GuildNpcShopOpenHandler(GuildService guilds, GuildNpcShopService shop)
    : PacketHandler<CLIENT_GAME_GUILD_NPC_SHOP_OPEN>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GUILD_NPC_SHOP_OPEN req)
    {
        var reply = new GAME_CLIENT_GUILD_NPC_SHOP_OPEN { Result = await Open(ctx, req) };

        await ctx.SendAsync(PacketType.GameClientGuildNpcShopOpen, reply);
    }

    private async Task<int> Open(PacketContext ctx, CLIENT_GAME_GUILD_NPC_SHOP_OPEN req)
    {
        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var member))
        {
            return GuildService.ErrorCode(PacketError.GuildNotMember);
        }

        if (!guilds.Can(member, "Can_Inventory"))
        {
            return GuildService.ErrorCode(PacketError.GuildNotAuthority);
        }

        if (await shop.FirstDominionAsync(guild.Id) == 0)
        {
            return GuildService.ErrorCode(PacketError.GuildNpcShopNotHaveDominion);
        }

        if (shop.IsOpen(guild))
        {
            return GuildService.ErrorCode(PacketError.GuildNpcShopAlreadyOpen);
        }

        var boundsError = CheckBounds(req);
        if (boundsError != 0)
        {
            return boundsError;
        }

        if (await guilds.AddCurrencyAsync(guild.Id, shop.SellCostType, -req.SellCount) is null)
        {
            return GuildService.ErrorCode(PacketError.GuildNpcShopNotEnhoughSellGoods);
        }

        await shop.ReturnUnsoldAsync(guild);
        guild.ShopState = GuildNpcShopService.StateOpen;
        guild.ShopSellCostType = shop.SellCostType;
        guild.ShopSellCount = req.SellCount;
        guild.ShopSellRemain = req.SellCount;
        guild.ShopSellPrice = req.SellPrice;
        guild.ShopEndTime = UnixTime.Now + GuildNpcShopService.SaleSeconds;
        await guilds.SaveAsync();

        await shop.NotifyAsync(guild, reopen: false);

        return 0;
    }

    private int CheckBounds(CLIENT_GAME_GUILD_NPC_SHOP_OPEN req)
    {
        if (req.SellCount < guilds.Info("GuildNpcShopSellMoneyMinValue", 1))
        {
            return GuildService.ErrorCode(PacketError.GuildNpcShopSellMoneyMinUnder);
        }

        if (req.SellCount > guilds.Info("GuildNpcShopSellMoneyMaxValue", int.MaxValue))
        {
            return GuildService.ErrorCode(PacketError.GuildNpcShopSellMoneyMaxCostOver);
        }

        if (req.SellPrice < guilds.Info("GuildNpcShopBuyMoneyMinValue", 1))
        {
            return GuildService.ErrorCode(PacketError.GuildNpcShopRowPrice);
        }

        if (req.SellPrice > guilds.Info("GuildNpcShopBuyMoneyMaxValue", int.MaxValue))
        {
            return GuildService.ErrorCode(PacketError.GuildNpcShopHighPrice);
        }

        return 0;
    }
}
