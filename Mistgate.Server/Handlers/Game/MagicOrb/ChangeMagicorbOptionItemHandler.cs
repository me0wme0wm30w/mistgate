using Mistgate.Domain.Items;
using Mistgate.Game.Items;
using Mistgate.Game.Items.Enhancement;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.MagicOrb;

/// <summary>
/// CLIENT_GAME_CHANGE_MAGICORB_OPTION_ITEM {item_uid}: pay ITEM_MAGICORB_OPTION_CHANGE (MainType, SubType, Grade, Level)
/// and roll candidate orb options (kept pending) -> GAME_CLIENT_CHANGE_MAGICORB_OPTION_ITEM.
/// </summary>
[Packet(PacketType.ClientGameChangeMagicorbOptionItem)]
public sealed class ChangeMagicorbOptionItemHandler(RerollService rerolls, ItemOpsService itemOps)
    : PacketHandler<CLIENT_GAME_CHANGE_MAGICORB_OPTION_ITEM>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHANGE_MAGICORB_OPTION_ITEM req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var reply = new GAME_CLIENT_CHANGE_MAGICORB_OPTION_ITEM();
        var item = await itemOps.FindAsync(characterId, req.ItemUid);
        var definition = item is null ? null : itemOps.Def(item.ItemIndex);
        var changes = new ItemChanges();

        if (item is null || definition is null)
        {
            reply.Result = ItemOpsService.ErrNotFound;
        }
        else
        {
            reply.Result = await ChangeOptionsAsync(characterId, item, definition, changes, reply);
        }

        reply.CostInfo.AddRange(changes.Costs);
        reply.DelItemList.AddRange(changes.Stacks);

        await ctx.SendAsync(PacketType.GameClientChangeMagicorbOptionItem, reply);
    }

    private async Task<int> ChangeOptionsAsync(
        long characterId,
        InventoryItem item,
        CsvRow definition,
        ItemChanges changes,
        GAME_CLIENT_CHANGE_MAGICORB_OPTION_ITEM reply)
    {
        var row = itemOps.Table("ITEM_MAGICORB_OPTION_CHANGE").Rows.FirstOrDefault(change =>
            change.Int("MainType") == definition.Int("MainType")
            && change.Int("SubType") == definition.Int("SubType")
            && change.Int("Grade") == definition.Int("Grade")
            && change.Int("Level") == Math.Max(1, item.Level));

        var costs = row is null
            ? []
            : ItemOpsService.Cost(row, "NeedCostType01", "NeedCostCount01")
                .Concat(ItemOpsService.Cost(row, "NeedCostType02", "NeedCostCount02"))
                .ToList();
        var materials = row is null ? [] : ItemOpsService.Pairs(row, "NeedItemUseId{0:00}", "NeedItemCount{0:00}", 1);

        var result = await itemOps.ChargeAsync(characterId, changes, materials, costs, exclude: [item.Id]);
        if (result != ItemOpsService.Ok)
        {
            return result;
        }

        var options = rerolls.RollMagicOrb(item);
        var payload = ItemOpsService.EncodeOptions(options);
        await rerolls.SetPendingAsync(characterId, RerollKind.MagicOrbOption, item.Id, payload);
        await rerolls.SaveAsync();

        reply.RandomOptionList.AddRange(ItemOpsService.OptionInfos(options));

        return result;
    }
}
