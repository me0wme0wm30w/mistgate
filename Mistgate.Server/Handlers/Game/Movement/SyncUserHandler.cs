using Mistgate.Game.World;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Movement;

/// <summary>
/// CLIENT_GAME_SYNC_USER (movement): update the player's world state, broadcast GAME_CLIENT_SYNC_USER to everyone who
/// can see them, and persist the position (throttled to every 5 s).
/// </summary>
[Packet(PacketType.ClientGameSyncUser)]
public sealed class SyncUserHandler(MovementService movement) : PacketHandler<_packet_c_syncUser>
{
    public override Task HandleAsync(PacketContext ctx, _packet_c_syncUser req) => movement.SyncAsync(ctx, req);
}
