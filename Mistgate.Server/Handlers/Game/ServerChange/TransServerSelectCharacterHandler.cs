using Mistgate.Game.WorldServers;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.ServerChange;

/// <summary>
/// CLIENT_GAME_TRANS_SERVER_SELECT_CHARACTER: first request on the visited world's Gateway after an expedition /
/// Domination start (trans server type 1 / 3) -> WORLD_CLIENT_SELECT_CHARACTER, then the normal NOTIFY_WARP_READY flow.
/// </summary>
[Packet(PacketType.ClientGameTransServerSelectCharacter)]
public sealed class TransServerSelectCharacterHandler(ServerTravelService travel)
    : PacketHandler<CLIENT_GAME_TRANS_SERVER_SELECT_CHARACTER>
{
    public override Task HandleAsync(PacketContext ctx, CLIENT_GAME_TRANS_SERVER_SELECT_CHARACTER req) =>
        travel.SelectAsync(ctx, (long)req.CharacterUid, isReturn: false);
}
