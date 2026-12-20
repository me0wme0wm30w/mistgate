using Mistgate.Game.UserEvents;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Event;

/// <summary>
/// CLIENT_GAME_BINGO_GOLDEN_KEY_PURCHASES {EventId, SelectIndex} -> pays PurchasePrice, calls the chosen cell
/// -> GAME_CLIENT_BINGO_GOLDEN_KEY_PURCHASES.
/// </summary>
[Packet(PacketType.ClientGameBingoGoldenKeyPurchases)]
public sealed class BingoGoldenKeyPurchasesHandler(UserEventService events, BingoEventService bingo)
    : PacketHandler<CLIENT_GAME_BINGO_GOLDEN_KEY_PURCHASES>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_BINGO_GOLDEN_KEY_PURCHASES req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var (result, bag, calls) = await bingo.BingoCallAsync(characterId, req.EventId, req.SelectIndex);

        var reply = new GAME_CLIENT_BINGO_GOLDEN_KEY_PURCHASES { Result = result };
        if (events.Event(req.EventId) is { } userEvent)
        {
            reply.EventInfo = await events.ViewAsync(characterId, userEvent);
        }

        reply.CallingNumbers.AddRange(calls);
        reply.CostInfo.AddRange(bag.CostInfos);
        reply.ItemInfo.AddRange(bag.ItemViews);
        reply.RewardCostInfo.AddRange(bag.GrantedCostBalances);
        reply.RewardItemInfo.AddRange(bag.Granted);

        await ctx.SendAsync(PacketType.GameClientBingoGoldenKeyPurchases, reply);
    }
}
