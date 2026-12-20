using Mistgate.Game.Characters;
using Mistgate.Game.WorldServers;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.ServerChange;

/// <summary>
/// CLIENT_GAME_CONQUER_SERVER_INFO -> GAME_CLIENT_CONQUER_SERVER_INFO: today's Domination rounds, entries used this
/// round,
/// players on the Domination server.
/// </summary>
[Packet(PacketType.ClientGameConquerServerInfo)]
public sealed class ConquerServerInfoHandler(ConquerServerService conquer, CharacterService characters)
    : PacketHandler<CLIENT_GAME_CONQUER_SERVER_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CONQUER_SERVER_INFO req)
    {
        var reply = new GAME_CLIENT_CONQUER_SERVER_INFO();
        if (ctx.Session.CharacterId is { } characterId && await characters.FindAsync(characterId) is { } character)
        {
            reply = await conquer.ConquerInfoAsync(character);
        }

        await ctx.SendAsync(PacketType.GameClientConquerServerInfo, reply);
    }
}
