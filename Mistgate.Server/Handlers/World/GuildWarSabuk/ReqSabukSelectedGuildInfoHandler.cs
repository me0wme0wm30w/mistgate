using Mistgate.Game.GuildWars.Sabuk;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.GuildWarSabuk;

/// <summary>
/// CLIENT_WORLD_REQ_SABUK_SELECTED_GUILD_INFO -> WORLD_CLIENT_ACK_SABUK_SELECTED_GUILD_INFO: guilds admitted to the
/// current round (previous round's holders) + status.
/// </summary>
[Packet(PacketType.ClientWorldReqSabukSelectedGuildInfo)]
public sealed class ReqSabukSelectedGuildInfoHandler(SabukInfoService sabukInfo)
    : PacketHandler<CLIENT_WORLD_REQ_SABUK_SELECTED_GUILD_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_REQ_SABUK_SELECTED_GUILD_INFO req)
    {
        var reply = new WORLD_CLIENT_ACK_SABUK_SELECTED_GUILD_INFO { SabukInfo = sabukInfo.SabukInfo() };

        var selectedGuildIds = await sabukInfo.SelectedGuildsAsync();
        var selectedGuilds = selectedGuildIds.Select(
            guildId => new _sabuk_selected_guild_info { GuildUid = (ulong)guildId });
        reply.SabukSelectedGuildInfoList.AddRange(selectedGuilds);

        await ctx.SendAsync(PacketType.WorldClientAckSabukSelectedGuildInfo, reply);
    }
}
