using Mistgate.Domain.Items;
using Mistgate.Game.Items;
using Mistgate.Game.Items.Crafting;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_UPGRADE_ANCIENT_TREASURE_ALL {item_make_id, upgrade_list}: batch upgrade
/// -> GAME_CLIENT_UPGRADE_ANCIENT_TREASURE_ALL.
/// </summary>
[Packet(PacketType.ClientGameUpgradeAncientTreasureAll)]
public sealed class UpgradeAncientTreasureAllHandler(
    AncientTreasureService treasures,
    ItemOpsService itemOps,
    CharacterStatsService stats) : PacketHandler<CLIENT_GAME_UPGRADE_ANCIENT_TREASURE_ALL>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_UPGRADE_ANCIENT_TREASURE_ALL req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var changes = new ItemChanges();
        var reply = new GAME_CLIENT_UPGRADE_ANCIENT_TREASURE_ALL { Result = ItemOpsService.ErrFailed, IsEnd = true };
        var upgraded = new List<(_auto_item_upgrade_result_info Info, InventoryItem? Item)>();

        foreach (var upgrade in req.UpgradeList)
        {
            var (result, succeeded, item) = await treasures.UpgradeAsync(
                characterId,
                (int)req.ItemMakeId,
                upgrade.UpgradeItemUid,
                upgrade.UseItemUid,
                changes);
            if (result != ItemOpsService.Ok)
            {
                continue;
            }

            reply.Result = ItemOpsService.Ok;
            var info = new _auto_item_upgrade_result_info
            {
                UpgradeItemUid = upgrade.UpgradeItemUid,
                UseItemUid = upgrade.UseItemUid,
                SlotIndex = upgrade.SlotIndex,
                UpgradeResult = succeeded ? 1 : 0,
            };
            upgraded.Add((info, item));
        }

        if (reply.Result == ItemOpsService.Ok)
        {
            await treasures.SaveAsync();
        }

        // Result uids are read after saving so newly created items carry their ids.
        foreach (var (info, item) in upgraded)
        {
            info.UpgradeResultUid = item is null ? 0 : (ulong)item.Id;
            reply.UpgradeList.Add(info);
        }

        reply.CostInfo.AddRange(changes.Used());
        reply.MaterialItems.AddRange(changes.Stacks);
        reply.UpgradeItem.AddRange(itemOps.Views(changes));

        await ctx.SendAsync(PacketType.GameClientUpgradeAncientTreasureAll, reply);
        await stats.PushAsync(ctx, ctx.Session.CharacterId ?? 0);
    }
}
