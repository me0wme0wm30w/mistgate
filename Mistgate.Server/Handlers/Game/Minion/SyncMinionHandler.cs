using Google.Protobuf;
using Mistgate.Game.World;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Minion;

/// <summary>
/// CLIENT_GAME_SYNCLIENT_GAME_MINION (the enum name is CLIENT_GAME_SYNC_MINION, mangled by a "C_" -> "CLIENT_GAME_"
/// rename) carries _packet_c_sync_minion {uid, loc, rot, state}: the player's minion (summon) moved. Relayed to the
/// players that see the owner as GAME_CLIENT_SYNCLIENT_GAME_MINION (_packet_s_sync_minion). The current client neither
/// sends nor reads these (its summons are client-side), so this only matters to older clients.
/// </summary>
[Packet(PacketType.ClientGameSynclientGameMinion)]
public sealed class SyncMinionHandler(WorldService world) : PacketHandler<_packet_c_sync_minion>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_sync_minion req)
    {
        if (ctx.Session.CharacterId is not { } characterId || world.Find(characterId) is not { } owner) return;

        var sync = new _packet_s_sync_minion { Uid = req.Uid, Loc = req.Loc, Rot = req.Rot, State = req.State };

        foreach (var observer in world.Observers(owner))
        {
            await observer.Session.SendAsync((ushort)PacketType.GameClientSynclientGameMinion, sync.ToByteArray());
        }
    }
}
