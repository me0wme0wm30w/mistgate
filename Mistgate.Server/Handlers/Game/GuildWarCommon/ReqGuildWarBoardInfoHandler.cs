using Mistgate.Game.GuildWars.Battlefields;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.GuildWarCommon;

/// <summary>
/// CLIENT_GAME_REQ_GUILD_WAR_BOARD_INFO {info_req_kind} -> the board of the caller's war (siege / plunder board:
/// GAME_CLIENT_NTF_SIEGE_BOARD_INFO with both camps' counts and the own camp's positions) +
/// GAME_CLIENT_ACK_GUILD_WAR_BOARD_INFO {result}.
/// </summary>
[Packet(PacketType.ClientGameReqGuildWarBoardInfo)]
public sealed class ReqGuildWarBoardInfoHandler(GuildWarBoardService board)
    : PacketHandler<CLIENT_GAME_REQ_GUILD_WAR_BOARD_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_REQ_GUILD_WAR_BOARD_INFO req)
    {
        var result = await board.SendAsync(ctx, null, req.InfoReqKind);

        await ctx.SendAsync(
            PacketType.GameClientAckGuildWarBoardInfo,
            new GAME_CLIENT_ACK_GUILD_WAR_BOARD_INFO { Result = result });
    }
}
