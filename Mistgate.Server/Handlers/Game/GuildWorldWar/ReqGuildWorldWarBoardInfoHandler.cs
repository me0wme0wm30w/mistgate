using Mistgate.Game.GuildWars.Battlefields;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.GuildWorldWar;

/// <summary>
/// CLIENT_GAME_REQ_GUILD_WORLD_WAR_BOARD_INFO (62001) -> GAME_CLIENT_ACK_GUILD_WORLD_WAR_BOARD_INFO (59501): world-war
/// twin of REQ_GUILD_WAR_BOARD_INFO (60462). No world war runs, so there is no board to stream: result 0, like the idle
/// guild-war board. The world war (cross-server guild tournament) exists in the protocol only as packet ids: no messages
/// of its own, the client neither sends nor handles them and no table defines it. The request carries its guild-war twin's
/// message (CLIENT_GAME_REQ_GUILD_WAR_BOARD_INFO {info_req_kind}) and the reply goes out on the world-war ack id with the
/// twin's reply message. The board of the caller's running war battlefield (cross-server ones included) is pushed like the
/// guild-war board (GuildWarBoardService); off a battlefield the result is the not-on-battlefield error.
/// </summary>
[Packet(PacketType.ClientGameReqGuildWorldWarBoardInfo)]
public sealed class ReqGuildWorldWarBoardInfoHandler(GuildWarBoardService board)
    : PacketHandler<CLIENT_GAME_REQ_GUILD_WAR_BOARD_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_REQ_GUILD_WAR_BOARD_INFO req)
    {
        var result = await board.SendAsync(ctx, null, req.InfoReqKind);

        await ctx.SendAsync(
            PacketType.GameClientAckGuildWorldWarBoardInfo,
            new GAME_CLIENT_ACK_GUILD_WAR_BOARD_INFO { Result = result });
    }
}
