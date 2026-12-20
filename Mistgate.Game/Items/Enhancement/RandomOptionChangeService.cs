using Mistgate.Domain.Items;
using Mistgate.GameData;

namespace Mistgate.Game.Items.Enhancement;

/// <summary>
/// Random option change with option locks. The price is the item's ITEM_OPTION_GRADE row (ITEM Grade, Tier and
/// ItemOptionType; the highest tier at or below the item's when its own tier has no row), normal or Special* columns.
/// Its OptionLockGroupId names the ITEM_OPTION_LOCK row: how many slots may be locked and what each lock count adds.
/// Locked slots keep their option in the candidate; the other slots are rolled from the item's option group, avoiding
/// the locked option types while other types remain. The candidate and its locks are kept pending until decided.
/// </summary>
public sealed class RandomOptionChangeService(RerollService rerolls, ItemOpsService itemOps)
{
    private const int MaxRandomOptions = 6;
    private const int MaxDistinctAttempts = 50;

    /// <summary>Pay, roll and keep a candidate pending. Nothing changes unless the result is <see cref="ItemOpsService.Ok"/>.</summary>
    public async Task<RandomOptionChangeResult> ChangeAsync(
        long characterId,
        InventoryItem item,
        bool special,
        IReadOnlyCollection<int> lockedSlots,
        ItemChanges changes)
    {
        var price = Price(item, special);
        if (price is null || !ValidLocks(item, lockedSlots, price.LockCountMax))
        {
            return new RandomOptionChangeResult(ItemOpsService.ErrState, []);
        }

        var result = await itemOps.ChargeAsync(
            characterId,
            changes,
            price.Materials,
            price.CostsFor(lockedSlots.Count),
            exclude: [item.Id]);

        if (result != ItemOpsService.Ok)
        {
            return new RandomOptionChangeResult(result, []);
        }

        var options = lockedSlots.Count == 0 ? rerolls.RollRandom(item, special) : RollKeeping(item, special, lockedSlots);
        var payload = RandomOptionPayload.Encode(options, lockedSlots);
        await rerolls.SetPendingAsync(characterId, RerollKind.RandomOption, item.Id, payload, special);
        await rerolls.SaveAsync();

        return new RandomOptionChangeResult(ItemOpsService.Ok, options);
    }

    /// <summary>The price of a change of <paramref name="item"/>, or null when its options cannot be changed that way.</summary>
    public RandomOptionChangePrice? Price(InventoryItem item, bool special)
    {
        var definition = itemOps.Def(item.ItemIndex);
        var row = definition is null ? null : GradeRow(definition);

        if (row is null || (special && row.Int("ItemOptionSpecialType") == 0))
        {
            return null;
        }

        var prefix = special ? "Special" : "";
        var costs = ItemOpsService.Cost(row, prefix + "NeedCost01Id", prefix + "NeedCost01Count")
            .Concat(ItemOpsService.Cost(row, prefix + "NeedCost02Id", prefix + "NeedCost02Count"))
            .ToList();
        var materials = ItemOpsService.Pairs(row, prefix + "NeedItemUseID{0:00}", prefix + "NeedItemCount{0:00}", 1);

        var lockGroup = row.Int("OptionLockGroupId");
        var locks = lockGroup > 0 ? itemOps.Table("ITEM_OPTION_LOCK").Find("OptionLockGroupId", lockGroup) : null;
        if (locks is null)
        {
            return new RandomOptionChangePrice(costs, materials, 0, 0, []);
        }

        var lockMax = Math.Clamp(locks.Int(prefix + "RandomOptionLockCountMax"), 0, MaxRandomOptions);
        var lockCounts = Enumerable.Range(1, lockMax)
            .Select(count => locks.Long($"{prefix}RandomOptionLockCostCount{count:00}"))
            .ToList();

        return new RandomOptionChangePrice(costs, materials, lockMax, locks.Int(prefix + "RandomOptionLockCostId"), lockCounts);
    }

    /// <summary>Distinct slots (1-based) of options the item has, no more than <paramref name="lockCountMax"/>.</summary>
    public static bool ValidLocks(InventoryItem item, IReadOnlyCollection<int> lockedSlots, int lockCountMax)
    {
        return lockedSlots.Count <= lockCountMax
            && lockedSlots.Distinct().Count() == lockedSlots.Count
            && lockedSlots.All(slot => slot >= 1 && slot <= item.RandomOptions.Count);
    }

    private CsvRow? GradeRow(CsvRow definition)
    {
        var grade = definition.Int("Grade");
        var tier = definition.Int("Tier");
        var optionType = definition.Int("ItemOptionType");

        return itemOps.Table("ITEM_OPTION_GRADE").Rows
            .Where(row => row.Int("ItemGrade") == grade
                && row.Int("ItemOptionType") == optionType
                && row.Int("ItemTier") <= tier)
            .MaxBy(row => row.Int("ItemTier"));
    }

    /// <summary>A candidate that keeps the locked slots' options in place and rolls every other slot.</summary>
    private List<ItemOption> RollKeeping(InventoryItem item, bool special, IReadOnlyCollection<int> lockedSlots)
    {
        var attribute = rerolls.Attribute(item.ItemIndex);
        var groupId = attribute?.Int(special ? "SpecialRandomOptionGroupId" : "RandomOptionGroupId") ?? 0;
        var countMax = attribute?.Int(special ? "RandomSpecialOptionCountMax" : "RandomOptionCountMax") ?? 0;

        var wanted = countMax <= 0 ? item.RandomOptions.Count : countMax;
        var count = Math.Clamp(Math.Max(wanted, lockedSlots.Max()), 1, MaxRandomOptions);

        var slots = new ItemOption?[count];
        foreach (var slot in lockedSlots)
        {
            var kept = item.RandomOptions[slot - 1];
            slots[slot - 1] = new ItemOption { Type = kept.Type, Value = kept.Value };
        }

        var rows = groupId > 0 ? itemOps.Table("ITEM_OPTION_RANDOM").Where("RandomOptionGroupId", groupId).ToList() : [];
        if (rows.Count == 0)
        {
            FillFrom(slots, itemOps.RollOptions(item, count));
        }
        else
        {
            FillFromGroup(slots, rows);
        }

        return slots.OfType<ItemOption>().ToList();
    }

    /// <summary>
    /// Fill the open slots from an ITEM_OPTION_RANDOM group, not repeating a type already present while other types
    /// remain (after too many attempts any type is taken, so every slot is filled).
    /// </summary>
    private void FillFromGroup(ItemOption?[] slots, List<CsvRow> rows)
    {
        var distinctTypes = rows.Select(row => row.Int("AttributeType")).Distinct().Count();

        var attempt = 0;
        int open;

        while ((open = Array.IndexOf(slots, null)) >= 0)
        {
            attempt++;
            var row = rows[Math.Max(0, ItemOpsService.Pick(rows, candidate => candidate.Int("OptionRate")))];
            var type = row.Int("AttributeType");
            var present = slots.OfType<ItemOption>().ToList();

            if (attempt <= MaxDistinctAttempts && present.Any(option => option.Type == type) && distinctTypes > present.Count)
            {
                continue;
            }

            slots[open] = new ItemOption { Type = type, Value = rerolls.OptionValue(row.Int("OptionTypeValue")) };
        }
    }

    /// <summary>Fill the open slots in order with rolled options, those whose type is not already present first.</summary>
    private static void FillFrom(ItemOption?[] slots, List<ItemOption> rolled)
    {
        var fresh = new Queue<ItemOption>(rolled.OrderBy(option => slots.Any(kept => kept?.Type == option.Type)));

        for (var slot = 0; slot < slots.Length && fresh.Count > 0; slot++)
        {
            slots[slot] ??= fresh.Dequeue();
        }
    }
}
