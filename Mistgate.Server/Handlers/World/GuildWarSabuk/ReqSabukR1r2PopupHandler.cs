using Mistgate.Game.GuildWars.Sabuk;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.GuildWarSabuk;

/// <summary>
/// CLIENT_WORLD_REQ_SABUK_R1R2_POPUP -> WORLD_CLIENT_ACK_SABUK_R1R2_POPUP: round 1/2 fields with capture / outpost
/// holders.
/// </summary>
[Packet(PacketType.ClientWorldReqSabukR1R2Popup)]
public sealed class ReqSabukR1r2PopupHandler(SabukInfoService sabukInfo)
    : PacketHandler<CLIENT_WORLD_REQ_SABUK_R1R2_POPUP>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_REQ_SABUK_R1R2_POPUP req)
    {
        var popup = await sabukInfo.R1R2PopupAsync();

        await ctx.SendAsync(PacketType.WorldClientAckSabukR1R2Popup, popup);
    }
}
