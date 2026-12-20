using Mistgate.Game.UserEvents;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Event;

/// <summary>
/// CLIENT_GAME_LINE_BINGO_CUMULATIVE_REWARD {EventId} -> grants line-count rewards (BingoType 3)
/// -> GAME_CLIENT_LINE_BINGO_CUMULATIVE_REWARD.
/// </summary>
[Packet(PacketType.ClientGameLineBingoCumulativeReward)]
public sealed class LineBingoCumulativeRewardHandler(UserEventService events, BingoEventService bingo)
    : PacketHandler<CLIENT_GAME_LINE_BINGO_CUMULATIVE_REWARD>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_LINE_BINGO_CUMULATIVE_REWARD req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var (result, bag) = await bingo.BingoLineRewardAsync(characterId, req.EventId);

        var reply = new GAME_CLIENT_LINE_BINGO_CUMULATIVE_REWARD { Result = result };
        if (events.Event(req.EventId) is { } userEvent)
        {
            reply.EventInfo = await events.ViewAsync(characterId, userEvent);
        }

        reply.CostInfo.AddRange(bag.CostInfos);
        reply.ItemInfo.AddRange(bag.ItemViews);
        reply.RewardCostInfo.AddRange(bag.GrantedCostBalances);
        reply.RewardItemInfo.AddRange(bag.Granted);

        await ctx.SendAsync(PacketType.GameClientLineBingoCumulativeReward, reply);
    }
}
