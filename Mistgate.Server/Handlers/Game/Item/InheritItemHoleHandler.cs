using Mistgate.Domain.Items;
using Mistgate.Game.Items;
using Mistgate.Game.Items.Enhancement;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_INHERIT_ITEM_HOLE {item_hole_inheritance_id, target_hole_item_uid, material_item_uid}: pay
/// ITEM_HOLE_INHERITANCE, roll MaterialTier{n}Rate and on success move the material's hole options onto the target; the
/// material is consumed -> GAME_CLIENT_INHERIT_ITEM_HOLE {hole_inheritance_result 1 success / 0 fail}.
/// </summary>
[Packet(PacketType.ClientGameInheritItemHole)]
public sealed class InheritItemHoleHandler(RerollService rerolls, ItemOpsService itemOps, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_INHERIT_ITEM_HOLE>
{
    private const int MaxMaterialTier = 4;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_INHERIT_ITEM_HOLE req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var reply = new GAME_CLIENT_INHERIT_ITEM_HOLE();
        var target = await itemOps.FindAsync(characterId, req.TargetHoleItemUid);
        var material = await itemOps.FindAsync(characterId, req.MaterialItemUid);
        var inheritance = itemOps.Table("ITEM_HOLE_INHERITANCE").Find("UniqueId", req.ItemHoleInheritanceId);
        var changes = new ItemChanges();

        if (target is null || material is null || target.Id == material.Id || inheritance is null)
        {
            reply.Result = ItemOpsService.ErrNotFound;
        }
        else
        {
            // Read the material's holes before charging, since charging consumes the material.
            var holes = await rerolls.ExtrasAsync(material.Id, ItemExtraKind.Hole);
            int holeCount = material.HoleCount;
            int tier = Math.Clamp(itemOps.Def(material.ItemIndex)?.Int("Tier") ?? 1, 1, MaxMaterialTier);

            reply.Result = await itemOps.ChargeAsync(
                characterId,
                changes,
                [(inheritance.Int("NeedItemUseId"), inheritance.Long("NeedItemCount"))],
                ItemOpsService.Cost(inheritance, "NeedCost", "NeedCostCount"),
                [(req.MaterialItemUid, 1)]);
            if (reply.Result == ItemOpsService.Ok)
            {
                bool succeeded = ItemOpsService.Roll(inheritance.Int($"MaterialTier{tier}Rate"));
                if (succeeded)
                {
                    var inherited = holes.Select(hole => new ItemExtraOption
                    {
                        Slot = hole.Slot,
                        Value1 = hole.Value1,
                        Value2 = hole.Value2,
                        SubValues = hole.SubValues,
                    });
                    await rerolls.ReplaceExtrasAsync(target.Id, ItemExtraKind.Hole, inherited);
                    target.HoleCount = Math.Max(target.HoleCount, holeCount);
                }

                await rerolls.ReplaceExtrasAsync(material.Id, ItemExtraKind.Hole, []);
                await rerolls.SaveAsync();

                reply.HoleInheritanceResult = succeeded ? 1 : 0;
            }
        }

        if (target is not null)
        {
            reply.InheritanceHoleItem = await itemOps.ViewFullAsync(target);
        }

        reply.CostInfo.AddRange(changes.Costs);
        reply.DelItemList.AddRange(changes.Stacks);

        await ctx.SendAsync(PacketType.GameClientInheritItemHole, reply);
        await stats.PushAsync(ctx, ctx.Session.CharacterId ?? 0);
    }
}
