using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Enter;

/// <summary>
/// CLIENT_GAME_DATA_SEQUENTIAL_PACKET: after WARP_START the client asks for its whole state in one go. Every request of
/// the client's login-loading set (GameData/login_sequence.json) is dispatched through
/// the router as if the client had sent it, so each one is answered by its own handler.
/// </summary>
[Packet(PacketType.ClientGameDataSequentialPacket)]
public sealed class DataSequentialHandler(GameTables data) : PacketHandler<CLIENT_GAME_DATA_SEQUENTIAL_PACKET>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_DATA_SEQUENTIAL_PACKET req)
    {
        ctx.Log.LogInformation("game: sending login data ({Count} requests)", data.LoginSequence.Count);

        foreach (var packetId in data.LoginSequence)
        {
            await ctx.DispatchAsync((PacketType)packetId);
        }
    }
}
