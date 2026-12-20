using Mistgate.Game.Items;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_JEWEL_COMPOSE {meterials}: combine jewels of one tier/grade into ITEM_JEWEL_COMPOSE.ResultItemId, paying
/// ITEM_JEWEL_TIER.ComposeCost*. No reply in this client build; changes are pushed.
/// </summary>
[Packet(PacketType.ClientGameJewelCompose)]
public sealed class JewelComposeHandler(ItemOpsService itemOps) : PacketHandler<CLIENT_GAME_JEWEL_COMPOSE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_JEWEL_COMPOSE req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var firstJewel = req.Meterials.Count == 0
            ? null
            : await itemOps.FindAsync(characterId, req.Meterials[0].Itemuid);
        var jewel = firstJewel is null ? null : itemOps.Def(firstJewel.ItemIndex);
        if (jewel is null)
        {
            return;
        }

        int tier = jewel.Int("Tier");
        int grade = jewel.Int("Grade");
        var compose = itemOps.Table("ITEM_JEWEL_COMPOSE").Rows
            .FirstOrDefault(row => row.Int("Tier") == tier && row.Int("Grade") == grade);
        var tierRow = itemOps.Table("ITEM_JEWEL_TIER").Rows
            .FirstOrDefault(row => row.Int("Tier") == tier && row.Int("Grade") == grade);
        if (compose is null)
        {
            return;
        }

        var changes = new ItemChanges();
        var costs = tierRow is null ? [] : ItemOpsService.Cost(tierRow, "ComposeCostType", "ComposeCostValue");
        var materials = req.Meterials.Select(material => (material.Itemuid, Math.Max(1, material.Itemcount)));
        if (await itemOps.ChargeAsync(characterId, changes, costs: costs, uids: materials) != ItemOpsService.Ok)
        {
            return;
        }

        await itemOps.GiveItemAsync(characterId, compose.Int("ResultItemId"), 1, changes);
        await itemOps.SaveAsync();

        await ItemOpsService.PushAsync(ctx, changes);
    }
}
