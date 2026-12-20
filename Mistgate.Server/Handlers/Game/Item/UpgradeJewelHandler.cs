using Mistgate.Domain.Growth;
using Mistgate.Game.Growth;
using Mistgate.Game.Items;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_UPGRADE_JEWEL {item_uid, jewel_slot, material_jewel_item}: consume the material jewels and raise the
/// socketed jewel to its ITEM_JEWEL_COMPOSE result (same tier and grade). No reply in this client build; changes are
/// pushed.
/// </summary>
[Packet(PacketType.ClientGameUpgradeJewel)]
public sealed class UpgradeJewelHandler(ItemOpsService itemOps, GrowthService growth) : PacketHandler<CLIENT_GAME_UPGRADE_JEWEL>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_UPGRADE_JEWEL req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var socket = await growth.BindingAsync(characterId, BindingKind.Jewel, (long)req.ItemUid, req.JewelSlot);
        var jewel = socket is null ? null : itemOps.Def((int)socket.Value);
        if (socket is null || jewel is null)
        {
            return;
        }

        var compose = itemOps.Table("ITEM_JEWEL_COMPOSE").Rows.FirstOrDefault(row =>
            row.Int("Tier") == jewel.Int("Tier")
            && row.Int("Grade") == jewel.Int("Grade"));
        if (compose is null || itemOps.Def(compose.Int("ResultItemId")) is null)
        {
            return;
        }

        var changes = new ItemChanges();
        var materials = req.MaterialJewelItem.Select(material => (material.Itemuid, Math.Max(1, material.Itemcount)));
        if (await itemOps.ChargeAsync(characterId, changes, uids: materials) != ItemOpsService.Ok)
        {
            return;
        }

        socket.Value = compose.Int("ResultItemId");
        await itemOps.SaveAsync();

        await ItemOpsService.PushAsync(ctx, changes);
    }
}
