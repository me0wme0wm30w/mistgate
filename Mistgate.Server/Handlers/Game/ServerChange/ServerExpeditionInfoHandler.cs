using Mistgate.Game.Characters;
using Mistgate.Game.WorldServers;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.ServerChange;

/// <summary>
/// CLIENT_GAME_SERVER_EXPEDITION_INFO -> GAME_CLIENT_SERVER_EXPEDITION_INFO: today's expedition window (SYSTEM_DATA
/// Server_Visit_Open_Hour/Min + Keep_Time), the current destination / departure time, clan rank and lives.
/// </summary>
[Packet(PacketType.ClientGameServerExpeditionInfo)]
public sealed class ServerExpeditionInfoHandler(ExpeditionService expeditions, CharacterService characters)
    : PacketHandler<CLIENT_GAME_SERVER_EXPEDITION_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_SERVER_EXPEDITION_INFO req)
    {
        var reply = new GAME_CLIENT_SERVER_EXPEDITION_INFO();
        if (ctx.Session.CharacterId is { } characterId && await characters.FindAsync(characterId) is { } character)
        {
            reply = await expeditions.ExpeditionInfoAsync(character);
        }

        await ctx.SendAsync(PacketType.GameClientServerExpeditionInfo, reply);
    }
}
