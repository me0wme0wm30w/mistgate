using Mistgate.Domain.Items;
using Mistgate.Game.Items;
using Mistgate.Game.Items.Crafting;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.MagicOrb;

/// <summary>
/// CLIENT_GAME_SPECIAL_MAGICORB_UPGRADE_ALL {upgrade_list, make_item_idx}: batch special orb upgrade ->
/// GAME_CLIENT_SPECIAL_MAGICORB_UPGRADE_ALL.
/// </summary>
[Packet(PacketType.ClientGameSpecialMagicorbUpgradeAll)]
public sealed class SpecialMagicorbUpgradeAllHandler(
    AncientTreasureService upgrades,
    ItemOpsService itemOps,
    CharacterStatsService stats) : PacketHandler<CLIENT_GAME_SPECIAL_MAGICORB_UPGRADE_ALL>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_SPECIAL_MAGICORB_UPGRADE_ALL req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var changes = new ItemChanges();
        var reply = new GAME_CLIENT_SPECIAL_MAGICORB_UPGRADE_ALL { ErrorCode = ItemOpsService.ErrFailed, IsEnd = true };
        var upgraded = new List<(_auto_item_upgrade_result_info Info, InventoryItem? Item)>();

        foreach (var upgrade in req.UpgradeList)
        {
            var (result, success, item) = await upgrades.UpgradeAsync(
                characterId,
                (int)req.MakeItemIdx,
                upgrade.UpgradeItemUid,
                upgrade.UseItemUid,
                changes);
            if (result != ItemOpsService.Ok)
            {
                continue;
            }

            reply.ErrorCode = ItemOpsService.Ok;

            var info = new _auto_item_upgrade_result_info
            {
                UpgradeItemUid = upgrade.UpgradeItemUid,
                UseItemUid = upgrade.UseItemUid,
                SlotIndex = upgrade.SlotIndex,
                UpgradeResult = success ? 1 : 0,
            };
            upgraded.Add((info, item));
        }

        if (reply.ErrorCode == ItemOpsService.Ok)
        {
            await upgrades.SaveAsync();
        }

        // The result uid is read after saving, once the new item has its id.
        foreach (var (info, item) in upgraded)
        {
            info.UpgradeResultUid = item is null ? 0 : (ulong)item.Id;
            reply.UpgradeList.Add(info);
        }

        reply.CostInfo.AddRange(changes.Used());
        reply.MaterialItems.AddRange(changes.Stacks);
        reply.RewardIteminfo.AddRange(itemOps.Views(changes));

        await ctx.SendAsync(PacketType.GameClientSpecialMagicorbUpgradeAll, reply);
        await stats.PushAsync(ctx, ctx.Session.CharacterId ?? 0);
    }
}
