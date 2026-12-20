using Mistgate.Game.UserEvents;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Event;

/// <summary>
/// CLIENT_GAME_ROULETTE_EVENT_TURN {EventId, IsPurchaseRoulette} -> spin, move, grant cell + lap rewards
/// -> GAME_CLIENT_ROULETTE_EVENT_TURN.
/// </summary>
[Packet(PacketType.ClientGameRouletteEventTurn)]
public sealed class RouletteEventTurnHandler(RouletteEventService roulette)
    : PacketHandler<CLIENT_GAME_ROULETTE_EVENT_TURN>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_ROULETTE_EVENT_TURN req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var (result, board, goal, info) =
            await roulette.RouletteTurnAsync(characterId, req.EventId, req.IsPurchaseRoulette, null);

        var latestCosts = board.CostInfos
            .Concat(goal.CostInfos)
            .GroupBy(cost => cost.CostSubType)
            .Select(group => group.Last());
        var latestItems = board.ItemViews
            .Concat(goal.ItemViews)
            .GroupBy(item => item.ItemUid)
            .Select(group => group.Last());

        var reply = new GAME_CLIENT_ROULETTE_EVENT_TURN { Result = result, RouletteInfo = info };
        reply.CostInfo.AddRange(latestCosts);
        reply.ItemInfo.AddRange(latestItems);
        reply.RewardCostInfo.AddRange(board.GrantedCosts);
        reply.RewardItemInfo.AddRange(board.Granted);
        reply.GoalRewardCostInfo.AddRange(goal.GrantedCosts);
        reply.GoalRewardItemInfo.AddRange(goal.Granted);

        await ctx.SendAsync(PacketType.GameClientRouletteEventTurn, reply);
    }
}
