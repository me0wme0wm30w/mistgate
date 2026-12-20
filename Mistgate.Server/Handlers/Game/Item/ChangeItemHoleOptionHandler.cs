using Mistgate.Domain.Items;
using Mistgate.Game.Items;
using Mistgate.Game.Items.Enhancement;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_CHANGE_ITEM_HOLE_OPTION {change_hole_item_uid, material_item_uid, change_hole_index}: pay the
/// ITEM_HOLE_ENCHANT_MATERIAL row of the item's enchant group and roll a candidate hole option
/// -> GAME_CLIENT_CHANGE_ITEM_HOLE_OPTION.
/// </summary>
[Packet(PacketType.ClientGameChangeItemHoleOption)]
public sealed class ChangeItemHoleOptionHandler(RerollService rerolls, ItemOpsService itemOps)
    : PacketHandler<CLIENT_GAME_CHANGE_ITEM_HOLE_OPTION>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHANGE_ITEM_HOLE_OPTION req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var reply = new GAME_CLIENT_CHANGE_ITEM_HOLE_OPTION();
        var item = await itemOps.FindAsync(characterId, req.ChangeHoleItemUid);
        var definition = item is null ? null : itemOps.Def(item.ItemIndex);
        var material = req.MaterialItemUid == 0 ? null : await itemOps.FindAsync(characterId, req.MaterialItemUid);
        var changes = new ItemChanges();

        if (item is null || definition is null)
        {
            reply.Result = ItemOpsService.ErrNotFound;
        }
        else
        {
            var price = rerolls.HoleMaterialRow(definition, material);
            var costs = price is null
                ? []
                : ItemOpsService.Cost(price, "NeedCost01Id", "NeedCost01Count")
                    .Concat(ItemOpsService.Cost(price, "NeedCost02Id", "NeedCost02Count"))
                    .ToList();

            // A chosen material item is consumed by uid instead of the table's generic material.
            var materials = material is null && price is not null
                ? new List<(int, long)> { (price.Int("NeedItemUseId"), price.Long("NeedItemCount")) }
                : [];
            var chosenMaterial = material is null
                ? null
                : new[] { (req.MaterialItemUid, Math.Max(1, price?.Int("NeedItemCount") ?? 1)) };

            reply.Result = await itemOps.ChargeAsync(
                characterId,
                changes,
                materials,
                costs,
                chosenMaterial,
                exclude: [item.Id]);
            if (reply.Result == ItemOpsService.Ok)
            {
                var hole = rerolls.RollHole(price, Math.Max(1, req.ChangeHoleIndex));
                await rerolls.SetPendingAsync(characterId, RerollKind.Hole, item.Id, RerollService.EncodeHole(hole));
                await rerolls.SaveAsync();

                reply.ChangeHoleOptionInfo = hole;
            }
        }

        reply.CostInfo.AddRange(changes.Costs);
        reply.DelItemList.AddRange(changes.Stacks);

        await ctx.SendAsync(PacketType.GameClientChangeItemHoleOption, reply);
    }
}
