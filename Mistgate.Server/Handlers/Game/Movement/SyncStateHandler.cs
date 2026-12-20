using Mistgate.Game.World;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Movement;

/// <summary>CLIENT_GAME_SYNC_STATE (stance/animation change) -> GAME_CLIENT_SYNC_STATE to observers.</summary>
[Packet(PacketType.ClientGameSyncState)]
public sealed class SyncStateHandler(WorldService world) : PacketHandler<CLIENT_GAME_SYNC_STATE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_SYNC_STATE req)
    {
        if (ctx.Session.CharacterId is not { } characterId || world.Find(characterId) is not { } player) return;

        await world.SyncStateAsync(player, req.State, req.AnimState);
    }
}
