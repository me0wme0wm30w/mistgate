using Mistgate.Game.Characters;
using Mistgate.Game.WorldServers;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.ServerChange;

/// <summary>
/// CLIENT_GAME_SERVER_EXPEDITION_WORLD_LIST -> GAME_CLIENT_SERVER_EXPEDITION_WORLD_LIST: worlds of the region, which
/// can be
/// visited, visitors / max (Server_Visit_Max_Count).
/// </summary>
[Packet(PacketType.ClientGameServerExpeditionWorldList)]
public sealed class ServerExpeditionWorldListHandler(ExpeditionService expeditions, CharacterService characters)
    : PacketHandler<CLIENT_GAME_SERVER_EXPEDITION_WORLD_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_SERVER_EXPEDITION_WORLD_LIST req)
    {
        var reply = new GAME_CLIENT_SERVER_EXPEDITION_WORLD_LIST();
        if (ctx.Session.CharacterId is { } characterId && await characters.FindAsync(characterId) is { } character)
        {
            reply = await expeditions.ExpeditionWorldListAsync(character);
        }

        await ctx.SendAsync(PacketType.GameClientServerExpeditionWorldList, reply);
    }
}
