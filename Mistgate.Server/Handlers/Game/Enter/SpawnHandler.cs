using Mistgate.Game.World;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Enter;

/// <summary>
/// CLIENT_GAME_SPAWN (60232): the client asks to have its surroundings spawned again (old counterpart of END_LOADING's
/// zone entry; the current client ignores the reply GAME_CLIENT_SPAWN 19012, never sends 60232, and it has no message
/// of its own; decoded as _packet_c_warpZone {uid, uid_um, zone_unique}). For a player already in its zone (and in the
/// zone it names, when it names one) everything in view is sent again as APPEAR packets; before END_LOADING there is
/// nothing to spawn yet.
/// </summary>
[Packet(PacketType.ClientGameSpawn)]
public sealed class SpawnHandler(WorldService world) : PacketHandler<_packet_c_warpZone>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_warpZone req)
    {
        if (ctx.Session.CharacterId is not { } characterId || world.Find(characterId) is not { } player)
        {
            return;
        }

        if (req.ZoneUnique != 0 && (long)req.ZoneUnique != player.ZoneUid)
        {
            return;
        }

        await world.RespawnViewAsync(player);
    }
}
