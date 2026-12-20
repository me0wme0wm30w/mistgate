using Mistgate.Game.World;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Movement;

/// <summary>
/// CLIENT_GAME_SYNC_AIRWARK: movement while using Air Walk, sent about ten times a second. The payload is a
/// _packet_c_syncUser (loc, direction, moveSpeed, state 13 = air walk, anim, height, dest, time), so it is handled like
/// normal movement: observers see the air-walk state through GAME_CLIENT_SYNC_USER. No reply.
/// </summary>
[Packet(PacketType.ClientGameSyncAirwark)]
public sealed class SyncAirwalkHandler(MovementService movement) : PacketHandler<_packet_c_syncUser>
{
    public override Task HandleAsync(PacketContext ctx, _packet_c_syncUser req) => movement.SyncAsync(ctx, req);
}
