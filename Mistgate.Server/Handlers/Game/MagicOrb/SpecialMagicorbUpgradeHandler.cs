using Mistgate.Game.Items;
using Mistgate.Game.Items.Crafting;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.MagicOrb;

/// <summary>
/// CLIENT_GAME_SPECIAL_MAGICORB_UPGRADE {upgrade_item_uid, use_item_uid, make_item_idx}: ITEM_MAKE upgrade consuming
/// both orbs -> GAME_CLIENT_SPECIAL_MAGICORB_UPGRADE.
/// </summary>
[Packet(PacketType.ClientGameSpecialMagicorbUpgrade)]
public sealed class SpecialMagicorbUpgradeHandler(
    AncientTreasureService upgrades,
    ItemOpsService itemOps,
    CharacterStatsService stats) : PacketHandler<CLIENT_GAME_SPECIAL_MAGICORB_UPGRADE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_SPECIAL_MAGICORB_UPGRADE req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var changes = new ItemChanges();

        var (result, success, _) = await upgrades.UpgradeAsync(
            characterId,
            (int)req.MakeItemIdx,
            req.UpgradeItemUid,
            req.UseItemUid,
            changes);
        if (result == ItemOpsService.Ok)
        {
            await upgrades.SaveAsync();
        }

        var reply = new GAME_CLIENT_SPECIAL_MAGICORB_UPGRADE
        {
            UpgradeItemUid = req.UpgradeItemUid,
            UseItemUid = req.UseItemUid,
            MakeItemIdx = req.MakeItemIdx,
            UpgradeResult = success ? 1u : 0u,
            ErrorCode = (uint)result,
        };
        reply.CostInfo.AddRange(changes.Costs);
        reply.RewardIteminfo.AddRange(itemOps.Views(changes));
        reply.MaterialItems.AddRange(changes.Stacks);

        await ctx.SendAsync(PacketType.GameClientSpecialMagicorbUpgrade, reply);
        await stats.PushAsync(ctx, ctx.Session.CharacterId ?? 0);
    }
}
