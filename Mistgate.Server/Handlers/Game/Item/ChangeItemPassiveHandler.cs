using Mistgate.Domain.Items;
using Mistgate.Game.Items;
using Mistgate.Game.Items.Enhancement;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_CHANGE_ITEM_PASSIVE {item_uid}: pay ITEM_PASSIVE_CHANGE (Grade, Tier, MainType, SubType) and roll candidate
/// passives (ITEM_PASSIVE_RANDOM) -> GAME_CLIENT_CHANGE_ITEM_PASSIVE.
/// </summary>
[Packet(PacketType.ClientGameChangeItemPassive)]
public sealed class ChangeItemPassiveHandler(RerollService rerolls, ItemOpsService itemOps)
    : PacketHandler<CLIENT_GAME_CHANGE_ITEM_PASSIVE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHANGE_ITEM_PASSIVE req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var reply = new GAME_CLIENT_CHANGE_ITEM_PASSIVE();
        var item = await itemOps.FindAsync(characterId, req.ItemUid);
        var definition = item is null ? null : itemOps.Def(item.ItemIndex);
        var changes = new ItemChanges();

        if (item is null || definition is null)
        {
            reply.Result = ItemOpsService.ErrNotFound;
        }
        else
        {
            var price = itemOps.Table("ITEM_PASSIVE_CHANGE").Rows.FirstOrDefault(row =>
                row.Int("Grade") == definition.Int("Grade")
                && row.Int("Tier") == definition.Int("Tier")
                && row.Int("MainType") == definition.Int("MainType")
                && (row.Int("SubType") == 0 || row.Int("SubType") == definition.Int("SubType")));
            var costs = price is null
                ? []
                : ItemOpsService.Cost(price, "NeedCost01Id", "NeedCost01Count")
                    .Concat(ItemOpsService.Cost(price, "NeedCost02Id", "NeedCost02Count"))
                    .ToList();
            var materials = price is null
                ? []
                : new List<(int, long)> { (price.Int("NeedItemUseId"), price.Long("NeedItemCount")) };

            reply.Result = (uint)await itemOps.ChargeAsync(characterId, changes, materials, costs, exclude: [item.Id]);
            if (reply.Result == 0)
            {
                var passives = rerolls.RollPassives(item);
                var payload = RerollService.EncodePassives(passives);
                await rerolls.SetPendingAsync(characterId, RerollKind.Passive, item.Id, payload);
                await rerolls.SaveAsync();

                reply.ChangePassiveList.AddRange(passives);
            }
        }

        reply.CostInfo.AddRange(changes.Costs);
        reply.DelItemList.AddRange(changes.Stacks);

        await ctx.SendAsync(PacketType.GameClientChangeItemPassive, reply);
    }
}
