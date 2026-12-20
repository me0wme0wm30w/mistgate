using Mistgate.Game.Items;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_ITEM_SPECIAL_EXCHANGE {material_info, select_item_index}: exchange an item for a chosen one of its
/// ITEM_SPECIAL_EXCHANGE result group (ITEM_SPECIAL_EXCHANGE_RESULT), paying Exchange_ItemUseId and Exchange_Cost_*
/// -> GAME_CLIENT_ITEM_SPECIAL_EXCHANGE.
/// </summary>
[Packet(PacketType.ClientGameItemSpecialExchange)]
public sealed class ItemSpecialExchangeHandler(ItemOpsService itemOps)
    : PacketHandler<CLIENT_GAME_ITEM_SPECIAL_EXCHANGE>
{
    private const int CostSlots = 3;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_ITEM_SPECIAL_EXCHANGE req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var reply = new GAME_CLIENT_ITEM_SPECIAL_EXCHANGE();
        var item = req.MaterialInfo is null ? null : await itemOps.FindAsync(characterId, req.MaterialInfo.Itemuid);
        var definition = item is null ? null : itemOps.Def(item.ItemIndex);
        var character = await itemOps.CharacterAsync(characterId);
        var changes = new ItemChanges();

        var exchange = definition is null ? null : FindExchange(definition);
        var results = exchange is null ? [] : ResultsFor(exchange, character?.ClassId ?? 0);
        var chosen = req.SelectItemIndex != 0
            ? results.FirstOrDefault(row => row.Int("Result_Item_Id") == req.SelectItemIndex)
            : results.FirstOrDefault();

        if (item is null)
        {
            reply.Result = ItemOpsService.ErrNotFound;
        }
        else if (exchange is null || chosen is null)
        {
            reply.Result = ItemOpsService.ErrState;
        }
        else
        {
            var costs = Enumerable.Range(1, CostSlots)
                .SelectMany(n => ItemOpsService.Cost(exchange, $"Exchange_Cost_Type_{n}", $"Exchange_Cost_Value_{n}"))
                .ToList();
            reply.Result = await itemOps.ChargeAsync(
                characterId,
                changes,
                [(exchange.Int("Exchange_ItemUseId"), exchange.Long("Exchange_ItemUseId_Count"))],
                costs,
                [(req.MaterialInfo!.Itemuid, 1)]);

            if (reply.Result == ItemOpsService.Ok)
            {
                int resultItemId = chosen.Int("Result_Item_Id");
                await itemOps.GiveItemAsync(characterId, resultItemId, 1, changes, item.SmeltingLevel);
                await itemOps.SaveAsync();

                reply.ExchangeInfo = new _simple_item_info
                {
                    Itemindex = resultItemId,
                    Itemcount = 1,
                    ItemSmeltingLevel = item.SmeltingLevel,
                };
            }
        }

        reply.CostInfo.AddRange(changes.Costs);
        reply.UpdateStackItems.AddRange(changes.Stacks);
        reply.UpdateItems.AddRange(itemOps.Views(changes));

        await ctx.SendAsync(PacketType.GameClientItemSpecialExchange, reply);
    }

    private CsvRow? FindExchange(CsvRow definition)
    {
        return itemOps.Table("ITEM_SPECIAL_EXCHANGE").Rows.FirstOrDefault(row =>
            row.Int("Exchange_Enroll_Item_Main_Type") == definition.Int("MainType")
            && (row.Int("Exchange_Enroll_Item_Sub_Type") == 0
                || row.Int("Exchange_Enroll_Item_Sub_Type") == definition.Int("SubType"))
            && row.Int("Exchange_Enroll_Item_Grade") == definition.Int("Grade")
            && row.Int("Exchange_Enroll_Item_Tier") == definition.Int("Tier"));
    }

    /// <summary>The exchange's result rows open to every class or to <paramref name="classId"/>.</summary>
    private List<CsvRow> ResultsFor(CsvRow exchange, int classId)
    {
        return itemOps.Table("ITEM_SPECIAL_EXCHANGE_RESULT")
            .Where("Exchange_Result_Item_Group_Id", exchange.Int("Exchange_Result_Item_Group_Id"))
            .Where(row => row.Int("Exchange_Result_Class") == 0 || row.Int("Exchange_Result_Class") == classId)
            .ToList();
    }
}
