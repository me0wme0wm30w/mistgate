using Mistgate.Game.UserEvents;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Event;

/// <summary>
/// CLIENT_GAME_CREATE_BINGO_CARD {EventId} -> shuffles 1..25 into a persisted card -> GAME_CLIENT_CREATE_BINGO_CARD.
/// </summary>
[Packet(PacketType.ClientGameCreateBingoCard)]
public sealed class CreateBingoCardHandler(BingoEventService bingo) : PacketHandler<CLIENT_GAME_CREATE_BINGO_CARD>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CREATE_BINGO_CARD req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var (result, card) = await bingo.CreateBingoCardAsync(characterId, req.EventId);

        var reply = new GAME_CLIENT_CREATE_BINGO_CARD { Result = result };
        reply.BingoCard.AddRange(card);

        await ctx.SendAsync(PacketType.GameClientCreateBingoCard, reply);
    }
}
