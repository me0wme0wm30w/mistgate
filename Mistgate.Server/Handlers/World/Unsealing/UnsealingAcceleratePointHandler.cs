using Mistgate.Game.Items;
using Mistgate.Game.Items.Enhancement;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Unsealing;

/// <summary>
/// CLIENT_WORLD_UNSEALING_ACCELERATE_POINT {slot, point_type, point_value}: speed up a slot with currency ->
/// GAME_CLIENT_UNSEALING_ACCELERATE_POINT.
/// </summary>
[Packet(PacketType.ClientWorldUnsealingAcceleratePoint)]
public sealed class UnsealingAcceleratePointHandler(UnsealingService unsealing)
    : PacketHandler<CLIENT_WORLD_UNSEALING_ACCELERATE_POINT>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_UNSEALING_ACCELERATE_POINT req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var changes = new ItemChanges();

        var slot = await unsealing.FindAsync(characterId, req.UnsealingSlot);
        var result = slot is null
            ? ItemOpsService.ErrNotFound
            : await unsealing.AcceleratePointAsync(
                characterId,
                slot,
                req.UnsealingPointType,
                req.UnsealingPointValue,
                changes);

        if (result == ItemOpsService.Ok)
        {
            await unsealing.SaveAsync();
        }

        var reply = new GAME_CLIENT_UNSEALING_ACCELERATE_POINT
        {
            Result = result,
            UnsealingSlot = req.UnsealingSlot,
            TotalAccelerateTime = slot?.AccelerateSeconds ?? 0,
        };
        reply.UpdateCostInfo.AddRange(changes.Costs);
        reply.UpdateItems.AddRange(changes.Stacks);

        await ctx.SendAsync(PacketType.GameClientUnsealingAcceleratePoint, reply);
    }
}
