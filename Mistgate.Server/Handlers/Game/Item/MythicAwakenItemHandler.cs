using Mistgate.Game.Achievements;
using Mistgate.Game.Items;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_MYTHIC_AWAKEN_ITEM {awaken_item_uid}: awaken equipment into NPC_EQUIP_AWAKEN.AwakenItemId (row by use
/// id, needs SmeltingCount), paying Material0n / NeedCost* -> GAME_CLIENT_MYTHIC_AWAKEN_ITEM. The awakened item counts on
/// the awakening play-data counters by its main and sub type.
/// </summary>
[Packet(PacketType.ClientGameMythicAwakenItem)]
public sealed class MythicAwakenItemHandler(ItemOpsService itemOps, CharacterStatsService stats, PlayDataService playData)
    : PacketHandler<CLIENT_GAME_MYTHIC_AWAKEN_ITEM>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_MYTHIC_AWAKEN_ITEM req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var reply = new GAME_CLIENT_MYTHIC_AWAKEN_ITEM { AwakenItemUid = req.AwakenItemUid };
        var item = await itemOps.FindAsync(characterId, req.AwakenItemUid);
        var awaken = item is null
            ? null
            : itemOps.Table("NPC_EQUIP_AWAKEN").Rows
                .FirstOrDefault(row => itemOps.Matches(item, row.Int("EquipUseId")));
        var changes = new ItemChanges();

        if (item is null)
        {
            reply.Result = ItemOpsService.ErrNotFound;
        }
        else if (awaken is null
            || itemOps.Def(awaken.Int("AwakenItemId")) is null
            || item.SmeltingLevel < awaken.Int("SmeltingCount"))
        {
            reply.Result = ItemOpsService.ErrState;
        }
        else
        {
            var materials = ItemOpsService.Pairs(awaken, "Material{0:00}UseId", "Material{0:00}Count", 2);
            var costs = ItemOpsService.Cost(awaken, "NeedCostType", "NeedCostCount");
            reply.Result = await itemOps.ChargeAsync(characterId, changes, materials, costs, exclude: [item.Id]);

            if (reply.Result == ItemOpsService.Ok)
            {
                item.ItemIndex = awaken.Int("AwakenItemId");
                await itemOps.SaveAsync();

                var awakened = itemOps.Def(item.ItemIndex)!;
                var events = PlayDataEvents.Awakened(awakened.Int("MainType"), awakened.Int("SubType"));
                await playData.RecordAsync(ctx, characterId, events);
            }
        }

        if (item is not null)
        {
            reply.AwakenItems.Add(ItemOpsService.View(item));
        }

        reply.CostInfo.AddRange(changes.Costs);
        reply.UpdateStackItems.AddRange(changes.Stacks);

        await ctx.SendAsync(PacketType.GameClientMythicAwakenItem, reply);
        await stats.PushAsync(ctx, ctx.Session.CharacterId ?? 0);
    }
}
