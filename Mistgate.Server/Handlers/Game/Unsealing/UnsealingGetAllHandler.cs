using Mistgate.Game.Items;
using Mistgate.Game.Items.Enhancement;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Unsealing;

/// <summary>
/// CLIENT_GAME_UNSEALING_GET_ALL: collect every finished slot -> GAME_CLIENT_UNSEALING_GET_ALL {slots collected,
/// items}.
/// </summary>
[Packet(PacketType.ClientGameUnsealingGetAll)]
public sealed class UnsealingGetAllHandler(UnsealingService unsealing, ItemOpsService itemOps)
    : PacketHandler<CLIENT_GAME_UNSEALING_GET_ALL>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_UNSEALING_GET_ALL req)
    {
        var characterId = ctx.Session.CharacterId ?? 0;
        var changes = new ItemChanges();
        var reply = new GAME_CLIENT_UNSEALING_GET_ALL();

        foreach (var slot in await unsealing.ListAsync(characterId))
        {
            if (UnsealingService.Remaining(slot) != 0) continue;

            if (await unsealing.CollectAsync(characterId, slot, changes) == ItemOpsService.Ok)
            {
                reply.UnsealingSlot.Add(slot.Slot);
            }
        }

        if (reply.UnsealingSlot.Count == 0)
        {
            reply.Result = ItemOpsService.ErrState;
        }
        else
        {
            await unsealing.SaveAsync();
        }

        reply.UpdateCostInfo.AddRange(changes.Costs);
        reply.UpdateItems.AddRange(itemOps.Views(changes));
        await ctx.SendAsync(PacketType.GameClientUnsealingGetAll, reply);
    }
}
