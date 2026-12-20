using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.GuildNpcShop;

/// <summary>
/// CLIENT_GAME_GUILD_NPC_SHOP_CLOSE (60378) -> GAME_CLIENT_GUILD_NPC_SHOP_CLOSE. Stop the sale; unsold goods go back to
/// guild funds.
/// </summary>
[Packet(PacketType.ClientGameGuildNpcShopClose)]
public sealed class GuildNpcShopCloseHandler(GuildService guilds, GuildNpcShopService shop)
    : PacketHandler<CLIENT_GAME_GUILD_NPC_SHOP_CLOSE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GUILD_NPC_SHOP_CLOSE req)
    {
        var reply = new GAME_CLIENT_GUILD_NPC_SHOP_CLOSE { Result = await Close(ctx) };

        await ctx.SendAsync(PacketType.GameClientGuildNpcShopClose, reply);
    }

    private async Task<int> Close(PacketContext ctx)
    {
        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var member))
        {
            return GuildService.ErrorCode(PacketError.GuildNotMember);
        }

        if (!guilds.Can(member, "Can_Inventory"))
        {
            return GuildService.ErrorCode(PacketError.GuildNotAuthority);
        }

        if (guild.ShopState != GuildNpcShopService.StateOpen)
        {
            return GuildService.ErrorCode(PacketError.GuildNpcShopNotOpen);
        }

        guild.ShopState = GuildNpcShopService.StateClosed;
        await shop.ReturnUnsoldAsync(guild);
        await guilds.SaveAsync();

        await shop.NotifyAsync(guild, reopen: false);

        return 0;
    }
}
