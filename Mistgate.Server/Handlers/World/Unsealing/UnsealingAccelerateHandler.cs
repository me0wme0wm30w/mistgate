using Mistgate.Game.Items;
using Mistgate.Game.Items.Enhancement;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Unsealing;

/// <summary>
/// CLIENT_WORLD_UNSEALING_ACCELERATE {slot, is_use_item, count, item uid}: speed up a slot ->
/// GAME_CLIENT_UNSEALING_ACCELERATE.
/// </summary>
[Packet(PacketType.ClientWorldUnsealingAccelerate)]
public sealed class UnsealingAccelerateHandler(UnsealingService unsealing)
    : PacketHandler<CLIENT_WORLD_UNSEALING_ACCELERATE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_UNSEALING_ACCELERATE req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var changes = new ItemChanges();

        var slot = await unsealing.FindAsync(characterId, req.UnsealingSlot);
        var result = slot is null
            ? ItemOpsService.ErrNotFound
            : await unsealing.AccelerateAsync(
                characterId,
                slot,
                req.IsUseItem,
                req.UnsealingAccelerateCount,
                (ulong)req.UnsealingAccelerateItemUid,
                changes);

        if (result == ItemOpsService.Ok)
        {
            await unsealing.SaveAsync();
        }

        var reply = new GAME_CLIENT_UNSEALING_ACCELERATE
        {
            Result = result,
            UnsealingSlot = req.UnsealingSlot,
            TotalAccelerateTime = slot?.AccelerateSeconds ?? 0,
        };
        reply.UpdateCostInfo.AddRange(changes.Costs);
        reply.UpdateItems.AddRange(changes.Stacks);

        await ctx.SendAsync(PacketType.GameClientUnsealingAccelerate, reply);
    }
}
