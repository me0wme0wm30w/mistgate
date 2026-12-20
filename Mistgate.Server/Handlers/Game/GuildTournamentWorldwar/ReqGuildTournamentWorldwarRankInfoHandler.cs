using Mistgate.Game.GuildWars.Tournament;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.GuildTournamentWorldwar;

/// <summary>
/// World-war (cross-server) variant, same tournament: CLIENT_GAME_REQ_GUILD_TOURNAMENT_RANK_INFO ->
/// GAME_CLIENT_ACK_GUILD_TOURNAMENT_RANK_INFO: the fighters of the caller's match by score.
/// </summary>
[Packet(PacketType.ClientGameReqGuildTournamentWorldwarRankInfo)]
public sealed class ReqGuildTournamentWorldwarRankInfoHandler(GuildTournamentViewService views)
    : PacketHandler<CLIENT_GAME_REQ_GUILD_TOURNAMENT_RANK_INFO>
{
    public override Task HandleAsync(PacketContext ctx, CLIENT_GAME_REQ_GUILD_TOURNAMENT_RANK_INFO req)
    {
        var reply = new GAME_CLIENT_ACK_GUILD_TOURNAMENT_RANK_INFO();
        reply.UserRankingInfoList.AddRange(views.RankOf(ctx.Session.CharacterId));

        return ctx.SendAsync(PacketType.GameClientAckGuildTournamentWorldwarRankInfo, reply);
    }
}
