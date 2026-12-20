using Mistgate.Domain.Growth;
using Mistgate.Domain.Items;
using Mistgate.Game.Growth;
using Mistgate.Protocol;

namespace Mistgate.Game.Items.Enhancement;

/// <summary>
/// Enhancement transfer (CLIENT_GAME_TRANSFER_ITEM): a material item's enhancement (smelting count, special
/// enhancement step, refine step) moves onto a target and the material is used up. The tables hold no transfer rules,
/// so the transfer is limited to what keeps every value meaningful on the target: two different, unlocked items of the
/// same main type, sub type, grade and tier (and so the same special enhancement group), the material neither worn nor
/// slotted in a deck or spirit slot. Each value keeps the higher of the two.
/// </summary>
public sealed class TransferService(ItemOpsService itemOps, GrowthService growth)
{
    private static readonly string[] SameColumns = ["MainType", "SubType", "Grade", "Tier", "TranceGroup"];

    private static readonly BindingKind[] SlottingKinds =
    [
        BindingKind.MagicStone,
        BindingKind.MagicStoneDeck,
        BindingKind.MysticalPieceDeck,
        BindingKind.MagicOrbDeck,
        BindingKind.PetEquip,
        BindingKind.LuxuryCostume,
        BindingKind.VehicleItem,
    ];

    /// <summary>0 or the packet error; on success the target carries the material's enhancement.</summary>
    public async Task<int> TransferAsync(long characterId, InventoryItem? target, InventoryItem? material, ItemChanges changes)
    {
        var refusal = await RefusalAsync(characterId, target, material);
        if (refusal != 0)
        {
            return refusal;
        }

        int smeltingLevel = material!.SmeltingLevel;
        int tranceStep = material.TranceStep;
        int refineStep = material.RefineStep;

        var charged = await itemOps.ChargeAsync(characterId, changes, uids: [((ulong)material.Id, 1)]);
        if (charged != ItemOpsService.Ok)
        {
            return ChargeErrors.ToPacketError(charged);
        }

        target!.SmeltingLevel = Math.Max(target.SmeltingLevel, smeltingLevel);
        target.TranceStep = Math.Max(target.TranceStep, tranceStep);
        target.RefineStep = Math.Max(target.RefineStep, refineStep);

        return 0;
    }

    public Task SaveAsync() => itemOps.SaveAsync();

    private async Task<int> RefusalAsync(long characterId, InventoryItem? target, InventoryItem? material)
    {
        var targetDefinition = target is null ? null : itemOps.Def(target.ItemIndex);
        var materialDefinition = material is null ? null : itemOps.Def(material.ItemIndex);
        if (targetDefinition is null || materialDefinition is null || target!.Id == material!.Id)
        {
            return (int)PacketError.ItemNotExistItem;
        }

        if (target.IsLocked || material.IsLocked)
        {
            return (int)PacketError.ItemLockItem;
        }

        if (material.IsEquipped || await IsSlottedAsync(characterId, material.Id))
        {
            return (int)PacketError.ItemEquipNotUseMeterial;
        }

        if (SameColumns.Any(column => targetDefinition.Int(column) != materialDefinition.Int(column)))
        {
            return targetDefinition.Int("Grade") == materialDefinition.Int("Grade")
                ? (int)PacketError.ItemDiffMaintype
                : (int)PacketError.ItemDiffGrade;
        }

        return 0;
    }

    private async Task<bool> IsSlottedAsync(long characterId, long itemUid)
    {
        foreach (var kind in SlottingKinds)
        {
            var bindings = await growth.BindingsAsync(characterId, kind);
            if (bindings.Any(binding => binding.Value == itemUid))
            {
                return true;
            }
        }

        return false;
    }
}
