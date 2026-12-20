using Mistgate.Domain.Items;

namespace Mistgate.Game.Items.Crafting;

/// <summary>
/// Ancient treasure / special orb upgrades: an ITEM_MAKE recipe that also consumes the item being upgraded and one
/// material item.
/// </summary>
public sealed class AncientTreasureService(MakeService make, ItemOpsService itemOps)
{
    /// <summary>Returns (error, success, new item).</summary>
    public async Task<(int Result, bool Success, InventoryItem? Item)> UpgradeAsync(
        long characterId,
        int makeId,
        ulong upgradeUid,
        ulong materialUid,
        ItemChanges changes)
    {
        var recipe = make.Recipe(makeId);
        if (recipe is null)
        {
            return (ItemOpsService.ErrNotFound, false, null);
        }

        var upgraded = await itemOps.FindAsync(characterId, upgradeUid);
        if (upgraded is null)
        {
            return (ItemOpsService.ErrNotFound, false, null);
        }

        if (upgraded.IsEquipped)
        {
            return (ItemOpsService.ErrState, false, null);
        }

        var consumed = new List<(ulong, int)> { (upgradeUid, 1) };
        if (materialUid != 0 && materialUid != upgradeUid)
        {
            consumed.Add((materialUid, 1));
        }

        var grantedBefore = changes.Granted.Count;

        var made = await make.MakeAsync(characterId, recipe, 1, changes, extraUids: consumed);
        if (made.Result != ItemOpsService.Ok)
        {
            return (made.Result, false, null);
        }

        var newItem = changes.Granted.Count > grantedBefore ? changes.Granted[^1] : null;

        return (ItemOpsService.Ok, made.Made > 0, newItem);
    }

    public Task SaveAsync() => itemOps.SaveAsync();
}
