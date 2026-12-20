using Mistgate.Game.GuildWars.Siege;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.GuildWarSiege;

/// <summary>
/// CLIENT_WORLD_REQ_SIEGE_MAIL_RANK_INFO (60607) -> WORLD_CLIENT_ACK_SIEGE_MAIL_RANK_INFO. Result of the last siege
/// fought at the castle (camps, winner, ranking, MVP; see <see cref="SiegeMailRankService"/>); unknown siege = error.
/// </summary>
[Packet(PacketType.ClientWorldReqSiegeMailRankInfo)]
public sealed class ReqSiegeMailRankInfoHandler(SiegeMailRankService mailRank)
    : PacketHandler<CLIENT_WORLD_REQ_SIEGE_MAIL_RANK_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_REQ_SIEGE_MAIL_RANK_INFO req)
    {
        var reply = await mailRank.InfoAsync(req.SiegeTid);

        await ctx.SendAsync(PacketType.WorldClientAckSiegeMailRankInfo, reply);
    }
}
