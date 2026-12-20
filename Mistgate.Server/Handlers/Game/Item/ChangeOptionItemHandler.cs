using Mistgate.Game.Items;
using Mistgate.Game.Items.Enhancement;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_CHANGE_OPTION_ITEM {item_uid, is_special, lock_option_slot_list}: pay ITEM_OPTION_GRADE (plus the
/// ITEM_OPTION_LOCK price of the locked slots) and roll candidate random options, locked slots kept (kept pending)
/// -> GAME_CLIENT_CHANGE_OPTION_ITEM.
/// </summary>
[Packet(PacketType.ClientGameChangeOptionItem)]
public sealed class ChangeOptionItemHandler(RandomOptionChangeService optionChanges, ItemOpsService itemOps)
    : PacketHandler<CLIENT_GAME_CHANGE_OPTION_ITEM>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHANGE_OPTION_ITEM req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var reply = new GAME_CLIENT_CHANGE_OPTION_ITEM { IsSpecial = req.IsSpecial };
        var item = await itemOps.FindAsync(characterId, req.ItemUid);
        var changes = new ItemChanges();

        if (item is null)
        {
            reply.Result = ItemOpsService.ErrNotFound;
        }
        else
        {
            var lockedSlots = req.LockOptionSlotList.ToList();
            var change = await optionChanges.ChangeAsync(characterId, item, req.IsSpecial, lockedSlots, changes);

            reply.Result = (uint)change.Result;
            reply.RandomOptionList.AddRange(ItemOpsService.OptionInfos(change.Options));
        }

        reply.CostInfo.AddRange(changes.Costs);
        reply.DelItemList.AddRange(changes.Stacks);

        await ctx.SendAsync(PacketType.GameClientChangeOptionItem, reply);
    }
}
