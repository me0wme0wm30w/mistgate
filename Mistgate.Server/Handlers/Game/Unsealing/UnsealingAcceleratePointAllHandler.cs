using Mistgate.Game.Items;
using Mistgate.Game.Items.Enhancement;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Unsealing;

/// <summary>
/// CLIENT_GAME_UNSEALING_ACCELERATE_POINT_ALL {use_cost_type}: finish every running slot now, paying the remaining
/// minutes ->
/// GAME_CLIENT_UNSEALING_ACCELERATE_POINT_ALL.
/// </summary>
[Packet(PacketType.ClientGameUnsealingAcceleratePointAll)]
public sealed class UnsealingAcceleratePointAllHandler(UnsealingService unsealing)
    : PacketHandler<CLIENT_GAME_UNSEALING_ACCELERATE_POINT_ALL>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_UNSEALING_ACCELERATE_POINT_ALL req)
    {
        var characterId = ctx.Session.CharacterId ?? 0;
        var changes = new ItemChanges();
        var reply = new GAME_CLIENT_UNSEALING_ACCELERATE_POINT_ALL { Result = ItemOpsService.ErrState };

        var slots = await unsealing.ListAsync(characterId);
        foreach (var slot in slots.Where(slot => UnsealingService.Remaining(slot) > 0))
        {
            var finishCost = (int)Math.Min(int.MaxValue, unsealing.FinishCost(slot));
            var accelerateResult = await unsealing.AcceleratePointAsync(
                characterId,
                slot,
                req.UseCostType,
                finishCost,
                changes);

            if (accelerateResult != ItemOpsService.Ok)
            {
                // Slots finished before the failure still count; the error is reported only when none was finished.
                if (reply.Result != ItemOpsService.Ok)
                {
                    reply.Result = accelerateResult;
                }

                break;
            }

            reply.Result = ItemOpsService.Ok;
            reply.AccelerateInfo.Add(new _unsealing_accelerate_info
            {
                UnsealingSlot = slot.Slot,
                TotalAccelerateTime = slot.AccelerateSeconds,
                UnsealingItemIndex = slot.ItemIndex,
            });
        }

        if (reply.Result == ItemOpsService.Ok)
        {
            await unsealing.SaveAsync();
        }

        reply.UpdateCostInfo.AddRange(changes.Costs);
        await ctx.SendAsync(PacketType.GameClientUnsealingAcceleratePointAll, reply);
    }
}
