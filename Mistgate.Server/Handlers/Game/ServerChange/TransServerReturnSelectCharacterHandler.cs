using Mistgate.Game.WorldServers;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.ServerChange;

/// <summary>
/// CLIENT_GAME_TRANS_SERVER_RETURN_SELECT_CHARACTER (same message as TRANS_SERVER_SELECT_CHARACTER): first request on
/// the
/// home Gateway after WORLD_CLIENT_SERVER_EXPEDITION_RETURN_WORLD (trans server type 2) ->
/// WORLD_CLIENT_SELECT_CHARACTER;
/// the character is back where it left its home world.
/// </summary>
[Packet(PacketType.ClientGameTransServerReturnSelectCharacter)]
public sealed class TransServerReturnSelectCharacterHandler(ServerTravelService travel)
    : PacketHandler<CLIENT_GAME_TRANS_SERVER_SELECT_CHARACTER>
{
    public override Task HandleAsync(PacketContext ctx, CLIENT_GAME_TRANS_SERVER_SELECT_CHARACTER req) =>
        travel.SelectAsync(ctx, (long)req.CharacterUid, isReturn: true);
}
