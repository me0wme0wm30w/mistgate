using Mistgate.Game.GuildWars.Sabuk;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.GuildWarSabuk;

/// <summary>
/// CLIENT_WORLD_REQ_SABUK_DOMINION_WAR_INFO -> WORLD_CLIENT_ACK_SABUK_DOMINION_WAR_INFO: every round field
/// (GUILD_WAR_SABUK_ROUND) with its holder and outposts.
/// </summary>
[Packet(PacketType.ClientWorldReqSabukDominionWarInfo)]
public sealed class ReqSabukDominionWarInfoHandler(SabukInfoService sabukInfo)
    : PacketHandler<CLIENT_WORLD_REQ_SABUK_DOMINION_WAR_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_REQ_SABUK_DOMINION_WAR_INFO req)
    {
        var warInfo = await sabukInfo.DominionWarInfoAsync();

        await ctx.SendAsync(PacketType.WorldClientAckSabukDominionWarInfo, warInfo);
    }
}
