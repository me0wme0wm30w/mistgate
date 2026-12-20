using Mistgate.Game.GuildWars;
using Mistgate.Game.GuildWars.Battlefields;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.GuildTournamentWorldwar;

/// <summary>
/// World-war (cross-server) variant, same tournament: CLIENT_GAME_REQ_GUILD_TOURNAMENT_BOARD_INFO {info_req_kind} ->
/// GAME_CLIENT_NTF_GUILD_TOURNAMENT_BOARD_INFO (own fighters' positions, used skills, tactic points) +
/// GAME_CLIENT_ACK_GUILD_TOURNAMENT_BOARD_INFO {result}; not on the battlefield = NotGuildTournamentBattleField.
/// </summary>
[Packet(PacketType.ClientGameReqGuildTournamentWorldwarBoardInfo)]
public sealed class ReqGuildTournamentWorldwarBoardInfoHandler(GuildWarBoardService board)
    : PacketHandler<CLIENT_GAME_REQ_GUILD_TOURNAMENT_BOARD_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_REQ_GUILD_TOURNAMENT_BOARD_INFO req)
    {
        var result = await board.SendAsync(ctx, GuildWarKind.Tournament, req.InfoReqKind);

        await ctx.SendAsync(
            PacketType.GameClientAckGuildTournamentWorldwarBoardInfo,
            new GAME_CLIENT_ACK_GUILD_TOURNAMENT_BOARD_INFO { Result = result });
    }
}
