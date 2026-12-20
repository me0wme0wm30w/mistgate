using Mistgate.Game.GuildWars;
using Mistgate.Game.GuildWars.Battlefields;
using Mistgate.Game.GuildWars.Siege;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.GuildWarSiege;

/// <summary>
/// CLIENT_GAME_REQ_SIEGE_RANK_INFO -> GAME_CLIENT_ACK_SIEGE_RANK_INFO: the siege fighters by points (not in a siege =
/// NotSiegeBattleField).
/// </summary>
[Packet(PacketType.ClientGameReqSiegeRankInfo)]
public sealed class ReqSiegeRankInfoHandler(GuildWarBoardService board, SiegeRankingService ranking)
    : PacketHandler<CLIENT_GAME_REQ_SIEGE_RANK_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_REQ_SIEGE_RANK_INFO req)
    {
        var reply = new GAME_CLIENT_ACK_SIEGE_RANK_INFO();

        if (board.BattleOf(ctx.Session.CharacterId) is { Kind: GuildWarKind.Siege } battle)
        {
            reply.RankInfoList.AddRange(await ranking.RankAsync(battle));
        }
        else
        {
            reply.Result = (uint)PacketError.SiegeErrorNotSiegeBattleField;
        }

        await ctx.SendAsync(PacketType.GameClientAckSiegeRankInfo, reply);
    }
}
