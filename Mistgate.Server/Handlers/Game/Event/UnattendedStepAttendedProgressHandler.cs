using Mistgate.Game.UserEvents;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Event;

/// <summary>
/// CLIENT_GAME_UNATTENDED_STEP_ATTENDED_PROGRESS {EventId, EventStepNumber} -> claims the USER_EVENT_GOAL step reward
/// (missed step: pays RetryGoalCost) -> GAME_CLIENT_UNATTENDED_STEP_ATTENDED_PROGRESS.
/// </summary>
[Packet(PacketType.ClientGameUnattendedStepAttendedProgress)]
public sealed class UnattendedStepAttendedProgressHandler(UserEventService events)
    : PacketHandler<CLIENT_GAME_UNATTENDED_STEP_ATTENDED_PROGRESS>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_UNATTENDED_STEP_ATTENDED_PROGRESS req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var (result, bag, info) =
            await events.ProgressAsync(characterId, req.EventId, req.EventStepNumber, retry: true);

        var reply = new GAME_CLIENT_UNATTENDED_STEP_ATTENDED_PROGRESS { Result = result, EventInfo = info };
        reply.CostInfo.AddRange(bag.CostInfos);
        reply.ItemInfo.AddRange(bag.ItemViews);
        reply.RewardCostInfo.AddRange(bag.GrantedCostBalances);
        reply.RewardItemInfo.AddRange(bag.Granted);

        await ctx.SendAsync(PacketType.GameClientUnattendedStepAttendedProgress, reply);
    }
}
