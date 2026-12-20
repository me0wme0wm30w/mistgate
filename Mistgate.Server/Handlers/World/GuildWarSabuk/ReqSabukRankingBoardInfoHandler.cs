using Mistgate.Game.GuildWars.Sabuk;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.GuildWarSabuk;

/// <summary>
/// CLIENT_WORLD_REQ_SABUK_RANKING_BOARD_INFO -> WORLD_CLIENT_ACK_SABUK_RANKING_BOARD_INFO: guilds by best round reached
/// this cycle, battle period, castle owner.
/// </summary>
[Packet(PacketType.ClientWorldReqSabukRankingBoardInfo)]
public sealed class ReqSabukRankingBoardInfoHandler(SabukInfoService sabukInfo)
    : PacketHandler<CLIENT_WORLD_REQ_SABUK_RANKING_BOARD_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_REQ_SABUK_RANKING_BOARD_INFO req)
    {
        var rankingBoard = await sabukInfo.RankingBoardAsync();

        await ctx.SendAsync(PacketType.WorldClientAckSabukRankingBoardInfo, rankingBoard);
    }
}
