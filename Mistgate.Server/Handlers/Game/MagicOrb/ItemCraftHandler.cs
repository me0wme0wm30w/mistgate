using Mistgate.Game.Items;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.MagicOrb;

/// <summary>
/// CLIENT_GAME_ITEM_CRAFT {craft_id, material_list[slot, items]}: NPC_ITEM_CRAFT recipe. Client-chosen materials are
/// consumed by uid; item-type materials (MaterialType 1) not supplied are taken by id. Pays NeedCost0n ->
/// GAME_CLIENT_ITEM_CRAFT.
/// </summary>
[Packet(PacketType.ClientGameItemCraft)]
public sealed class ItemCraftHandler(ItemOpsService itemOps) : PacketHandler<CLIENT_GAME_ITEM_CRAFT>
{
    private const int MaterialSlotCount = 4;
    private const int CostSlotCount = 2;
    private const int ItemMaterialType = 1;
    private const int GroupMaterialType = 2;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_ITEM_CRAFT req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var reply = new GAME_CLIENT_ITEM_CRAFT();
        var recipe = itemOps.Table("NPC_ITEM_CRAFT").Find("CraftId", req.CraftId);
        var changes = new ItemChanges();

        if (recipe is null)
        {
            reply.Result = ItemOpsService.ErrNotFound;
        }
        else
        {
            reply.Result = await CraftAsync(characterId, recipe, req, changes);
        }

        reply.CostInfo.AddRange(changes.Costs);
        reply.UpdateStackItems.AddRange(changes.Stacks);
        reply.UpdateItems.AddRange(itemOps.Views(changes));

        await ctx.SendAsync(PacketType.GameClientItemCraft, reply);
    }

    private async Task<int> CraftAsync(long characterId, CsvRow recipe, CLIENT_GAME_ITEM_CRAFT req, ItemChanges changes)
    {
        var suppliedSlots = req.MaterialList.Select(material => material.Slot).ToHashSet();
        var materialSlots = Enumerable.Range(1, MaterialSlotCount);

        var takenById = materialSlots
            .Where(slot => recipe.Int($"MaterialType{slot:00}") == ItemMaterialType && !suppliedSlots.Contains(slot))
            .Select(slot => (recipe.Int($"MaterialId{slot:00}"), recipe.Long($"MaterialCount{slot:00}")))
            .ToList();
        bool missingGroup = materialSlots
            .Any(slot => recipe.Int($"MaterialType{slot:00}") == GroupMaterialType && !suppliedSlots.Contains(slot));
        var costs = Enumerable.Range(1, CostSlotCount)
            .SelectMany(slot => ItemOpsService.Cost(recipe, $"NeedCostType{slot:00}", $"NeedCostCount{slot:00}"))
            .ToList();

        if (missingGroup)
        {
            return ItemOpsService.ErrMaterial;
        }

        var suppliedItems = req.MaterialList
            .SelectMany(material => material.MaterialData)
            .Select(supplied => (supplied.ItemUid, Math.Max(1, supplied.Count)));

        var result = await itemOps.ChargeAsync(characterId, changes, takenById, costs, suppliedItems);
        if (result != ItemOpsService.Ok)
        {
            return result;
        }

        await itemOps.GiveItemAsync(characterId, recipe.Int("ItemId"), Math.Max(1, recipe.Int("ItemCount")), changes);
        await itemOps.SaveAsync();

        return result;
    }
}
