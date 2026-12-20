using Mistgate.Domain.Items;
using Mistgate.Game.Items;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_ITEM_RANDOM_EXCHANGE {material_info}: swap an item for a random one of the same kind. ITEM_RANDOM_EXCHANGE
/// (main/sub type + grade, Exchage_Item_List) or, for equipment, ITEM_RANDOM_EXCHANGE_EQUIP (Exchange_Input/Output lists);
/// pays Exchange_Cost_Item* and Exchange_Cost_Type / value -> GAME_CLIENT_ITEM_RANDOM_EXCHANGE.
/// </summary>
[Packet(PacketType.ClientGameItemRandomExchange)]
public sealed class ItemRandomExchangeHandler(ItemOpsService itemOps) : PacketHandler<CLIENT_GAME_ITEM_RANDOM_EXCHANGE>
{
    private const int EquipListSlots = 8;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_ITEM_RANDOM_EXCHANGE req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var reply = new GAME_CLIENT_ITEM_RANDOM_EXCHANGE();
        var item = req.MaterialInfo is null ? null : await itemOps.FindAsync(characterId, req.MaterialInfo.Itemuid);
        var definition = item is null ? null : itemOps.Def(item.ItemIndex);
        var changes = new ItemChanges();

        if (item is null || definition is null)
        {
            reply.Result = ItemOpsService.ErrNotFound;
            await ctx.SendAsync(PacketType.GameClientItemRandomExchange, reply);
            return;
        }

        var (exchange, pool) = FindEquipExchange(item.ItemIndex);
        if (exchange is null)
        {
            (exchange, pool) = FindGeneralExchange(item, definition);
        }

        pool = pool.Where(itemId => itemOps.Def(itemId) is not null).ToArray();

        if (exchange is null || pool.Length == 0)
        {
            reply.Result = ItemOpsService.ErrState;
        }
        else
        {
            reply.Result = await ChargeAsync(characterId, exchange, req.MaterialInfo!.Itemuid, changes);
            if (reply.Result == ItemOpsService.Ok)
            {
                int picked = pool[Random.Shared.Next(pool.Length)];
                await itemOps.GiveItemAsync(characterId, picked, 1, changes, item.SmeltingLevel);
                await itemOps.SaveAsync();

                reply.ExchangeInfo = new _simple_item_info
                {
                    Itemindex = picked,
                    Itemcount = 1,
                    ItemSmeltingLevel = item.SmeltingLevel,
                };
            }
        }

        reply.CostInfo.AddRange(changes.Costs);
        reply.UpdateStackItems.AddRange(changes.Stacks);
        reply.UpdateItems.AddRange(itemOps.Views(changes));

        await ctx.SendAsync(PacketType.GameClientItemRandomExchange, reply);
    }

    /// <summary>The first equipment exchange row whose input list holds the item, with the matching output list.</summary>
    private (CsvRow? Exchange, int[] Pool) FindEquipExchange(int itemIndex)
    {
        foreach (var row in itemOps.Table("ITEM_RANDOM_EXCHANGE_EQUIP").Rows)
        {
            for (int n = 1; n <= EquipListSlots; n++)
            {
                if (ParseIds(row[$"Exchange_Input_Item_List{n}"]).Contains(itemIndex))
                {
                    return (row, ParseIds(row[$"Exchange_Output_Item_List{n}"]));
                }
            }
        }

        return (null, []);
    }

    /// <summary>The exchange row for the item's main/sub type and grade; the pool excludes the item itself.</summary>
    private (CsvRow? Exchange, int[] Pool) FindGeneralExchange(InventoryItem item, CsvRow definition)
    {
        var exchange = itemOps.Table("ITEM_RANDOM_EXCHANGE").Rows.FirstOrDefault(row =>
            row.Int("Item_Main_Type") == definition.Int("MainType")
            && row.Int("Item_Sub_type") == definition.Int("SubType")
            && row.Int("Item_Grade") == definition.Int("Grade"));
        if (exchange is null)
        {
            return (null, []);
        }

        var pool = ParseIds(exchange["Exchage_Item_List"]).Where(itemId => itemId != item.ItemIndex).ToArray();

        return (exchange, pool);
    }

    private Task<int> ChargeAsync(long characterId, CsvRow exchange, ulong materialUid, ItemChanges changes)
    {
        // Both spellings of the cost value column exist in the table data.
        var costValueColumn = exchange["Exchage_Cost_Value"] != "" ? "Exchage_Cost_Value" : "Exchange_Cost_Value";
        var costs = ItemOpsService.Cost(exchange, "Exchange_Cost_Type", costValueColumn);

        return itemOps.ChargeAsync(
            characterId,
            changes,
            [(exchange.Int("Exchange_Cost_ItemId"), exchange.Long("Exchange_Cost_ItemValue"))],
            costs,
            [(materialUid, 1)]);
    }

    /// <summary>Parses a "(id,id,...)" list cell into its positive ids.</summary>
    private static int[] ParseIds(string raw)
    {
        return raw.Trim('(', ')')
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(text => int.TryParse(text, out var id) ? id : 0)
            .Where(id => id > 0)
            .ToArray();
    }
}
