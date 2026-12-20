using Mistgate.Game.Characters;
using Mistgate.Game.WorldServers;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Lobby;

/// <summary>CLIENT_LOBBY_CHARACTER_LIST_ALL_GLOBAL -> character list (on 13005, see LobbyViews).</summary>
[Packet(PacketType.ClientLobbyCharacterListAllGlobal)]
public sealed class CharacterListAllGlobalHandler(CharacterService characters, WorldRegistry worlds)
    : PacketHandler<CLIENT_LOBBY_CHARACTER_LIST_ALL_GLOBAL>
{
    public override Task HandleAsync(PacketContext ctx, CLIENT_LOBBY_CHARACTER_LIST_ALL_GLOBAL req) =>
        LobbyViews.SendCharacterListAsync(ctx, characters, worlds);
}
