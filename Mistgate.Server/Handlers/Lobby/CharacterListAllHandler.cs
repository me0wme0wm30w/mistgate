using Mistgate.Game.Characters;
using Mistgate.Game.WorldServers;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Lobby;

/// <summary>CLIENT_LOBBY_CHARACTER_LIST_ALL (older request variant) -> same list.</summary>
[Packet(PacketType.ClientLobbyCharacterListAll)]
public sealed class CharacterListAllHandler(CharacterService characters, WorldRegistry worlds)
    : PacketHandler<CLIENT_LOBBY_CHARACTER_LIST_ALL>
{
    public override Task HandleAsync(PacketContext ctx, CLIENT_LOBBY_CHARACTER_LIST_ALL req) =>
        LobbyViews.SendCharacterListAsync(ctx, characters, worlds);
}
