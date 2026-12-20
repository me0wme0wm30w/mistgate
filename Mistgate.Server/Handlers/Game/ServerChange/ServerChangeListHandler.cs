using Mistgate.Game.Characters;
using Mistgate.Game.WorldServers;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.ServerChange;

/// <summary>
/// CLIENT_GAME_SERVER_CHANGE_LIST -> GAME_CLIENT_SERVER_CHANGE_LIST {world_id_list}: the worlds the character can
/// transfer
/// to right now (same rule as SERVER_CHANGE_WORLD_LIST's server_change flag: open transfer targets other than its world
/// with a
/// free character slot). Legacy request: the current client uses SERVER_CHANGE_WORLD_LIST and ignores this reply.
/// </summary>
[Packet(PacketType.ClientGameServerChangeList)]
public sealed class ServerChangeListHandler(ServerChangeService changes, CharacterService characters)
    : PacketHandler<CLIENT_GAME_SERVER_CHANGE_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_SERVER_CHANGE_LIST req)
    {
        var reply = new GAME_CLIENT_SERVER_CHANGE_LIST();

        if (ctx.Session.CharacterId is { } characterId && await characters.FindAsync(characterId) is { } character)
        {
            var worldList = await changes.WorldListAsync(character);
            var transferTargets = worldList.WorldList
                .Where(world => world.ServerChange)
                .Select(world => (int)world.WorldId);

            reply.WorldIdList.AddRange(transferTargets);
        }

        await ctx.SendAsync(PacketType.GameClientServerChangeList, reply);
    }
}
