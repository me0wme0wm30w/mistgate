using Mistgate.Game.WorldServers;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.ServerChange;

/// <summary>
/// CLIENT_WORLD_REQUEST_TRANS_SERVER_RETURN: leave the expedition / Domination server ->
/// WORLD_CLIENT_SERVER_EXPEDITION_RETURN_WORLD {origin ip/port/world}; the client reconnects home and sends
/// CLIENT_GAME_TRANS_SERVER_RETURN_SELECT_CHARACTER.
/// </summary>
[Packet(PacketType.ClientWorldRequestTransServerReturn)]
public sealed class RequestTransServerReturnHandler(ServerTravelService travel)
    : PacketHandler<CLIENT_WORLD_REQUEST_TRANS_SERVER_RETURN>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_REQUEST_TRANS_SERVER_RETURN req)
    {
        var returnWorld = await travel.RequestReturnAsync(ctx);

        await ctx.SendAsync(PacketType.WorldClientServerExpeditionReturnWorld, returnWorld);
    }
}
