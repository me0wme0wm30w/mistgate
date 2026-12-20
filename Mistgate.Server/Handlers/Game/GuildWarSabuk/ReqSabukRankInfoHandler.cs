using Mistgate.Game.GuildWars.Sabuk;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.GuildWarSabuk;

/// <summary>
/// CLIENT_GAME_REQ_SABUK_RANK_INFO -> GAME_CLIENT_ACK_SABUK_RANK_INFO: fighters of the caller's sabuk field by score.
/// </summary>
[Packet(PacketType.ClientGameReqSabukRankInfo)]
public sealed class ReqSabukRankInfoHandler(SabukInfoService sabukInfo) : PacketHandler<CLIENT_GAME_REQ_SABUK_RANK_INFO>
{
    public override Task HandleAsync(PacketContext ctx, CLIENT_GAME_REQ_SABUK_RANK_INFO req)
    {
        var reply = new GAME_CLIENT_ACK_SABUK_RANK_INFO();
        reply.UserRankingInfoList.AddRange(sabukInfo.RankOf(ctx.Session.CharacterId));

        return ctx.SendAsync(PacketType.GameClientAckSabukRankInfo, reply);
    }
}
