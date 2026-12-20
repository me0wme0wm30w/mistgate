using Mistgate.Game.UserEvents;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Event;

/// <summary>
/// CLIENT_GAME_BINGO_DRAWING_NUMBER_REQUEST {EventId} -> uses the bingo item, calls a random number, grants number/line
/// rewards -> GAME_CLIENT_BINGO_DRAWING_NUMBER_REQUEST.
/// </summary>
[Packet(PacketType.ClientGameBingoDrawingNumberRequest)]
public sealed class BingoDrawingNumberRequestHandler(UserEventService events, BingoEventService bingo)
    : PacketHandler<CLIENT_GAME_BINGO_DRAWING_NUMBER_REQUEST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_BINGO_DRAWING_NUMBER_REQUEST req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var (result, bag, calls) = await bingo.BingoCallAsync(characterId, req.EventId, null);

        var reply = new GAME_CLIENT_BINGO_DRAWING_NUMBER_REQUEST { Result = result, DeleteItem = bag.FirstStack };
        if (events.Event(req.EventId) is { } userEvent)
        {
            reply.EventInfo = await events.ViewAsync(characterId, userEvent);
        }

        reply.CallingNumbers.AddRange(calls);
        reply.ItemInfo.AddRange(bag.ItemViews);
        reply.CostInfo.AddRange(bag.CostInfos);
        reply.RewardCostInfo.AddRange(bag.GrantedCostBalances);
        reply.RewardItemInfo.AddRange(bag.Granted);

        await ctx.SendAsync(PacketType.GameClientBingoDrawingNumberRequest, reply);
    }
}
