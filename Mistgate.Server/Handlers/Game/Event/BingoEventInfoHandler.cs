using Mistgate.Game.UserEvents;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Event;

/// <summary>
/// CLIENT_GAME_BINGO_EVENT_INFO {EventId} -> GAME_CLIENT_BINGO_EVENT_INFO: own card, called numbers, bingo ticket item
/// count.
/// </summary>
[Packet(PacketType.ClientGameBingoEventInfo)]
public sealed class BingoEventInfoHandler(BingoEventService bingo) : PacketHandler<CLIENT_GAME_BINGO_EVENT_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_BINGO_EVENT_INFO req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var (card, calls, _, _) = await bingo.BingoAsync(characterId, req.EventId);

        var reply = new GAME_CLIENT_BINGO_EVENT_INFO();
        reply.BingoCard.AddRange(card);
        reply.CallingNumbers.AddRange(calls);
        reply.EventLimitItem.AddRange(await bingo.BingoLimitAsync(characterId, req.EventId));

        await ctx.SendAsync(PacketType.GameClientBingoEventInfo, reply);
    }
}
