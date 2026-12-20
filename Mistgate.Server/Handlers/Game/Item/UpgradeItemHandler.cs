using Mistgate.Game.Items;
using Mistgate.Game.Items.Enhancement;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_UPGRADE_ITEM {upgrade_itemuid}: legacy one-step upgrade, handled as a smelting attempt with the table
/// materials. There is no reply: the upgraded (or broken) item, the materials and the costs are pushed.
/// </summary>
[Packet(PacketType.ClientGameUpgradeItem)]
public sealed class UpgradeItemHandler(SmeltingService smelting) : PacketHandler<CLIENT_GAME_UPGRADE_ITEM>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_UPGRADE_ITEM req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var changes = new ItemChanges();

        var smelt = await smelting.SmeltAsync(characterId, req.UpgradeItemuid, [], changes);
        if (smelt.Result != ItemOpsService.Ok)
        {
            return;
        }

        await smelting.SaveAsync();

        // the upgraded item goes out as an item update, a broken one as a stack of 0
        if (smelt.Broken)
        {
            changes.Stacks.Add(new _stack_item_info { Itemuid = req.UpgradeItemuid, Itemcount = 0 });
        }
        else if (smelt.Item is not null)
        {
            changes.Granted.Add(smelt.Item);
        }

        await ItemOpsService.PushAsync(ctx, changes);
    }
}
