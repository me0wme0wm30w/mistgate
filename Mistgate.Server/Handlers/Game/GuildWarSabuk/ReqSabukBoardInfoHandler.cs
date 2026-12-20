using Mistgate.Game.GuildWars;
using Mistgate.Game.GuildWars.Battlefields;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.GuildWarSabuk;

/// <summary>
/// CLIENT_GAME_REQ_SABUK_BOARD_INFO -> GAME_CLIENT_NTF_SABUK_BOARD_INFO (own fighters on the field) +
/// GAME_CLIENT_ACK_SABUK_BOARD_INFO {result}.
/// </summary>
[Packet(PacketType.ClientGameReqSabukBoardInfo)]
public sealed class ReqSabukBoardInfoHandler(GuildWarBoardService board)
    : PacketHandler<CLIENT_GAME_REQ_SABUK_BOARD_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_REQ_SABUK_BOARD_INFO req)
    {
        var result = await board.SendAsync(ctx, GuildWarKind.Sabuk, req.InfoReqKind);

        await ctx.SendAsync(
            PacketType.GameClientAckSabukBoardInfo,
            new GAME_CLIENT_ACK_SABUK_BOARD_INFO { Result = result });
    }
}
