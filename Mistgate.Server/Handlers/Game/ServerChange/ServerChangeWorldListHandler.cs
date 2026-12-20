using Mistgate.Game.Characters;
using Mistgate.Game.WorldServers;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.ServerChange;

/// <summary>
/// CLIENT_GAME_SERVER_CHANGE_WORLD_LIST -> GAME_CLIENT_SERVER_CHANGE_WORLD_LIST: every world, the account's characters
/// there
/// and whether it takes transfers.
/// </summary>
[Packet(PacketType.ClientGameServerChangeWorldList)]
public sealed class ServerChangeWorldListHandler(ServerChangeService changes, CharacterService characters)
    : PacketHandler<CLIENT_GAME_SERVER_CHANGE_WORLD_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_SERVER_CHANGE_WORLD_LIST req)
    {
        if (ctx.Session.CharacterId is not { } characterId
            || await characters.FindAsync(characterId) is not { } character)
        {
            await ctx.SendAsync(PacketType.GameClientServerChangeWorldList, new GAME_CLIENT_SERVER_CHANGE_WORLD_LIST());
            return;
        }

        var worldList = await changes.WorldListAsync(character);

        await ctx.SendAsync(PacketType.GameClientServerChangeWorldList, worldList);
    }
}
