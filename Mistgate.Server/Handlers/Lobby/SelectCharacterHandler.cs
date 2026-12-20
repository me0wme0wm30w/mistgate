using Mistgate.Config;
using Mistgate.Game.Auth;
using Mistgate.Game.Characters;
using Mistgate.Game.Cluster;
using Mistgate.Game.WorldServers;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Lobby;

/// <summary>
/// CLIENT_LOBBY_SELECT_CHARACTER -> WORLD_CLIENT_SELECT_CHARACTER. The real client keeps the Gateway socket and
/// sends NOTIFY_WARP_READY next; a reconnecting client redeems the key in CLIENT_GAME_AUTH. In a cluster the address is
/// the Gateway of the node hosting the character's world (a single node answers its own Gateway, as before).
/// </summary>
[Packet(PacketType.ClientLobbySelectCharacter)]
public sealed class SelectCharacterHandler(
    CharacterService characters,
    AuthTickets tickets,
    ServerConfig serverConfig,
    WorldRegistry worlds,
    ClusterTopologyRegistry topology)
    : PacketHandler<CLIENT_LOBBY_SELECT_CHARACTER>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_LOBBY_SELECT_CHARACTER req)
    {
        var character = await characters.FindAsync((long)req.CharacterUid);
        if (character is null || character.AccountId != ctx.Session.AccountId)
        {
            ctx.Log.LogWarning("lobby: select of foreign/unknown character {Id}", req.CharacterUid);
            return;
        }

        ctx.Session.CharacterId = character.Id;
        // The character's home world drives lists, chat, rankings and clans.
        ctx.Session.WorldId = character.WorldId;
        await characters.TouchLoginAsync(character);

        await ctx.SendAsync(new WORLD_CLIENT_SELECT_CHARACTER
        {
            GameserverIp = topology.Clustered ? worlds.HostOf(character.WorldId) : serverConfig.PublicHost,
            GameserverPort = topology.Clustered ? worlds.PortOf(character.WorldId) : serverConfig.GatewayPort,
            UidUm = (ulong)character.Id,
            AuthKey = await tickets.IssueAsync(character.AccountId, character.Id, character.WorldId),
        });
    }
}
