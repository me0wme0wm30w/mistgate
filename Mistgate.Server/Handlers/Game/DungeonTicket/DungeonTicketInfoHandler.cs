using Mistgate.Game.Instances;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.DungeonTicket;

/// <summary>
/// CLIENT_GAME_DUNGEON_TICKET_INFO -> GAME_CLIENT_DUNGEON_TICKET_INFO: every DUNGEON_TICKET type with own count (daily
/// refill).
/// </summary>
[Packet(PacketType.ClientGameDungeonTicketInfo)]
public sealed class DungeonTicketInfoHandler(DungeonService dungeons) : PacketHandler<CLIENT_GAME_DUNGEON_TICKET_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_DUNGEON_TICKET_INFO req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var reply = new GAME_CLIENT_DUNGEON_TICKET_INFO();
        reply.DungeonTicketInfoList.AddRange(await dungeons.AllTicketsAsync(characterId));

        await ctx.SendAsync(PacketType.GameClientDungeonTicketInfo, reply);
    }
}
