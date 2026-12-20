using Mistgate.Game.Items;
using Mistgate.Game.Items.Crafting;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_SPECIAL_MAKE_ITEM {makeitem_index, material_item_data[slot, uid]}: ITEM_MAKE recipe whose special materials
/// are the client-chosen items (consumed by uid) -> GAME_CLIENT_SPECIAL_MAKE_ITEM.
/// </summary>
[Packet(PacketType.ClientGameSpecialMakeItem)]
public sealed class SpecialMakeItemHandler(MakeService make, ItemOpsService itemOps)
    : PacketHandler<CLIENT_GAME_SPECIAL_MAKE_ITEM>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_SPECIAL_MAKE_ITEM req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var changes = new ItemChanges();
        var chosenMaterials = req.MaterialItemData
            .Where(material => material.ItemUid > 0)
            .Select(material => ((ulong)material.ItemUid, 1))
            .ToList();

        var recipe = make.Recipe((int)req.MakeitemIndex);
        var outcome = await make.MakeAsync(characterId, recipe, 1, changes, extraUids: chosenMaterials);
        if (outcome.Result == ItemOpsService.Ok)
        {
            await make.SaveAsync();
        }

        var reply = new GAME_CLIENT_SPECIAL_MAKE_ITEM
        {
            Result = outcome.Result,
            MakeitemIndex = (int)req.MakeitemIndex,
            MakeResult = outcome.Attempts.FirstOrDefault(),
        };
        reply.CostInfo.AddRange(changes.Costs);
        reply.DelItems.AddRange(changes.Stacks);

        var views = itemOps.Views(changes);
        if (views.Count > 0)
        {
            reply.MakeItem = views[0];
        }

        reply.UpdateItems.AddRange(views);

        await ctx.SendAsync(PacketType.GameClientSpecialMakeItem, reply);
    }
}
