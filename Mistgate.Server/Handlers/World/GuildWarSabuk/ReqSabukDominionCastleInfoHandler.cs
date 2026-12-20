using Mistgate.Game.Characters;
using Mistgate.Game.GuildWars;
using Mistgate.Game.GuildWars.Sabuk;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.GuildWarSabuk;

/// <summary>
/// CLIENT_WORLD_REQ_SABUK_DOMINION_CASTLE_INFO -> WORLD_CLIENT_ACK_SABUK_DOMINION_CASTLE_INFO: castle owner (dominion
/// 1001), its master profile, sabuk status.
/// </summary>
[Packet(PacketType.ClientWorldReqSabukDominionCastleInfo)]
public sealed class ReqSabukDominionCastleInfoHandler(ProfileService profiles, SabukInfoService sabukInfo)
    : PacketHandler<CLIENT_WORLD_REQ_SABUK_DOMINION_CASTLE_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_REQ_SABUK_DOMINION_CASTLE_INFO req)
    {
        var owner = await sabukInfo.OwnerAsync();
        var masterProfile = owner is null ? "" : (await profiles.GetAsync(owner.MasterId)).Profile ?? "";

        var reply = new WORLD_CLIENT_ACK_SABUK_DOMINION_CASTLE_INFO
        {
            OccupyGuildInfo = GuildWarViews.SabukGuild(owner),
            SabukInfo = sabukInfo.SabukInfo(),
            MasterProfile = masterProfile,
        };

        await ctx.SendAsync(PacketType.WorldClientAckSabukDominionCastleInfo, reply);
    }
}
