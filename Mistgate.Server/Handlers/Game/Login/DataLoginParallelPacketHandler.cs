using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Login;

/// <summary>
/// CLIENT_GAME_DATA_LOGIN_PARALLEL_PACKET: the parallel variant of CLIENT_GAME_DATA_SEQUENTIAL_PACKET — answer the
/// whole login data set (GameData/login_sequence.json) through the router, once per world entry.
/// </summary>
[Packet(PacketType.ClientGameDataLoginParallelPacket)]
public sealed class DataLoginParallelPacketHandler(GameTables data)
    : PacketHandler<CLIENT_GAME_DATA_LOGIN_PARALLEL_PACKET>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_DATA_LOGIN_PARALLEL_PACKET req)
    {
        foreach (var requestId in data.LoginSequence)
        {
            if (requestId != (ushort)PacketType.ClientGameDataLoginParallelPacket)
            {
                await ctx.DispatchAsync((PacketType)requestId);
            }
        }
    }
}
