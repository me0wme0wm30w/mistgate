using Mistgate.Game.Items;
using Mistgate.Game.Items.Enhancement;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Unsealing;

/// <summary>
/// CLIENT_WORLD_UNSEALING_GET {unsealing_slot}: collect a finished slot -> GAME_CLIENT_UNSEALING_GET {update_items}.
/// </summary>
[Packet(PacketType.ClientWorldUnsealingGet)]
public sealed class UnsealingGetHandler(UnsealingService unsealing, ItemOpsService itemOps)
    : PacketHandler<CLIENT_WORLD_UNSEALING_GET>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_UNSEALING_GET req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var changes = new ItemChanges();

        var slot = await unsealing.FindAsync(characterId, req.UnsealingSlot);
        var result = slot is null
            ? ItemOpsService.ErrNotFound
            : await unsealing.CollectAsync(characterId, slot, changes);

        if (result == ItemOpsService.Ok)
        {
            await unsealing.SaveAsync();
        }

        var reply = new GAME_CLIENT_UNSEALING_GET { Result = result, UnsealingSlot = req.UnsealingSlot };
        reply.UpdateCostInfo.AddRange(changes.Costs);
        reply.UpdateItems.AddRange(itemOps.Views(changes));

        await ctx.SendAsync(PacketType.GameClientUnsealingGet, reply);
    }
}
