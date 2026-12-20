using Mistgate.Game.Items;
using Mistgate.Game.Items.Enhancement;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Unsealing;

/// <summary>
/// CLIENT_WORLD_UNSEALING_REGISTER {unsealing_item_uid, unsealing_slot}: start unsealing an item ->
/// GAME_CLIENT_UNSEALING_REGISTER.
/// </summary>
[Packet(PacketType.ClientWorldUnsealingRegister)]
public sealed class UnsealingRegisterHandler(UnsealingService unsealing)
    : PacketHandler<CLIENT_WORLD_UNSEALING_REGISTER>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_UNSEALING_REGISTER req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var changes = new ItemChanges();

        var itemUid = (ulong)req.UnsealingItemUid;
        var (result, slot) = await unsealing.RegisterAsync(characterId, itemUid, req.UnsealingSlot, changes);
        if (result == ItemOpsService.Ok)
        {
            await unsealing.SaveAsync();
        }

        var reply = new GAME_CLIENT_UNSEALING_REGISTER { Result = result };
        if (slot is not null)
        {
            reply.UnsealingInfo = UnsealingService.View(slot);
        }

        reply.UpdateCostInfo.AddRange(changes.Costs);
        reply.UpdateItems.AddRange(changes.Stacks);

        await ctx.SendAsync(PacketType.GameClientUnsealingRegister, reply);
    }
}
