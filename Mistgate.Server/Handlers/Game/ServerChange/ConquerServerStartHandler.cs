using Mistgate.Game.WorldServers;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.ServerChange;

/// <summary>
/// CLIENT_GAME_CONQUER_SERVER_START -> GAME_CLIENT_CONQUER_SERVER_START {result, ip, port, conquer_server_world_id}:
/// round in progress, one entry per round (Conquer_Server_Enter_Count), conditions (SERVER_CHANGE_CONDITION type 6);
/// the
/// client reconnects and arrives at [Domination] Sabuk Castle (Conquer_Server_Arrival_Warp_locationID), a stage shared
/// by
/// all worlds.
/// </summary>
[Packet(PacketType.ClientGameConquerServerStart)]
public sealed class ConquerServerStartHandler(ConquerServerService conquer)
    : PacketHandler<CLIENT_GAME_CONQUER_SERVER_START>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CONQUER_SERVER_START req)
    {
        var reply = await conquer.StartConquerAsync(ctx);

        await ctx.SendAsync(PacketType.GameClientConquerServerStart, reply);
    }
}
