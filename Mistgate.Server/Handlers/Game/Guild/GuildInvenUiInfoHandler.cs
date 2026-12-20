using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Guild;

/// <summary>
/// CLIENT_GAME_GUILD_INVEN_UI_INFO (60374) -> GAME_CLIENT_GUILD_INVEN_UI_INFO. Guild inventory tab state (NPC shop
/// state).
/// </summary>
[Packet(PacketType.ClientGameGuildInvenUiInfo)]
public sealed class GuildInvenUiInfoHandler(GuildService guilds) : PacketHandler<CLIENT_GAME_GUILD_INVEN_UI_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GUILD_INVEN_UI_INFO req)
    {
        var reply = new GAME_CLIENT_GUILD_INVEN_UI_INFO();
        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, _))
        {
            reply.Result = GuildService.ErrorCode(PacketError.GuildNotMember);
        }
        else
        {
            reply.GuildShopState = guild.ShopState;
        }

        await ctx.SendAsync(PacketType.GameClientGuildInvenUiInfo, reply);
    }
}
