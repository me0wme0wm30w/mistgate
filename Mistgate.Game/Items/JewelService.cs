using Mistgate.Domain.Growth;
using Mistgate.Game.Growth;

namespace Mistgate.Game.Items;

/// <summary>
/// Jewels socketed into equipment (<see cref="BindingKind.Jewel"/>: owner = item uid, slot = jewel slot, value = jewel item index).
/// Socketing consumes the jewel item, extracting gives it back.
/// </summary>
public sealed class JewelService(ItemOpsService itemOps, GrowthService growth)
{
    public async Task<int> SocketAsync(long characterId, ulong itemUid, int slot, ulong jewelUid, ItemChanges changes)
    {
        if (await itemOps.FindAsync(characterId, itemUid) is null)
        {
            return ItemOpsService.ErrNotFound;
        }

        var jewel = await itemOps.FindAsync(characterId, jewelUid);
        if (jewel is null)
        {
            return ItemOpsService.ErrMaterial;
        }

        int jewelIndex = jewel.ItemIndex;
        var chargeResult = await itemOps.ChargeAsync(characterId, changes, uids: [(jewelUid, 1)]);
        if (chargeResult != ItemOpsService.Ok)
        {
            return chargeResult;
        }

        // A jewel already in the slot goes back to the bag.
        var replacedJewel = await growth.BindAsync(characterId, BindingKind.Jewel, (long)itemUid, slot, jewelIndex);
        if (replacedJewel > 0)
        {
            await itemOps.GiveItemAsync(characterId, (int)replacedJewel, 1, changes);
        }

        return ItemOpsService.Ok;
    }

    public async Task<int> ExtractAsync(long characterId, ulong itemUid, int slot, ItemChanges changes)
    {
        var binding = await growth.BindingAsync(characterId, BindingKind.Jewel, (long)itemUid, slot);
        if (binding is null)
        {
            return ItemOpsService.ErrNotFound;
        }

        var jewelIndex = (int)binding.Value;

        await growth.BindAsync(characterId, BindingKind.Jewel, (long)itemUid, slot, 0);
        await itemOps.GiveItemAsync(characterId, jewelIndex, 1, changes);

        return ItemOpsService.Ok;
    }

    public Task SaveAsync() => itemOps.SaveAsync();
}
