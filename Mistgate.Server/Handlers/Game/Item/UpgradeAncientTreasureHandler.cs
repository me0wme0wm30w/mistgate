using Mistgate.Game.Items;
using Mistgate.Game.Items.Crafting;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_UPGRADE_ANCIENT_TREASURE {item_make_id, upgrade_item_uid, material_item_uid}
/// -> GAME_CLIENT_UPGRADE_ANCIENT_TREASURE.
/// </summary>
[Packet(PacketType.ClientGameUpgradeAncientTreasure)]
public sealed class UpgradeAncientTreasureHandler(
    AncientTreasureService treasures,
    ItemOpsService itemOps,
    CharacterStatsService stats) : PacketHandler<CLIENT_GAME_UPGRADE_ANCIENT_TREASURE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_UPGRADE_ANCIENT_TREASURE req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var changes = new ItemChanges();

        var (result, upgraded, _) = await treasures.UpgradeAsync(
            characterId,
            req.ItemMakeId,
            req.UpgradeItemUid,
            req.MaterialItemUid,
            changes);
        if (result == ItemOpsService.Ok)
        {
            await treasures.SaveAsync();
        }

        var reply = new GAME_CLIENT_UPGRADE_ANCIENT_TREASURE { Result = result, UpgradeResult = upgraded ? 1 : 0 };
        reply.UpgradeItem.AddRange(itemOps.Views(changes));
        reply.MaterialItem.AddRange(changes.Stacks);
        reply.CostInfo.AddRange(changes.Costs);

        await ctx.SendAsync(PacketType.GameClientUpgradeAncientTreasure, reply);
        await stats.PushAsync(ctx, ctx.Session.CharacterId ?? 0);
    }
}
