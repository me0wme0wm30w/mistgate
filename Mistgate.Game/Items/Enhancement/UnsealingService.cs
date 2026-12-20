using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Unsealing;
using Mistgate.Game.Achievements;
using Mistgate.GameData;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Items.Enhancement;

/// <summary>
/// Unsealing slots (<see cref="UnsealingSlot"/>): a sealed item (ITEM.UnsealingType -> ITEM_UNSEALING) is registered for
/// NeedCost*, unseals after UnsealingTime minutes, can be accelerated by ITEM_UNSEALING_ACCELERATION items / currency or by
/// other players' support (SupportDecreaseTime minutes each), and opens into its box contents when collected. Each
/// collection counts on the unseal play-data counter.
/// </summary>
public sealed class UnsealingService(GameDbContext db, ItemOpsService itemOps, PlayDataService playData)
{
    public const int MaxSlots = 4;
    public const int MaxSupportCount = 10;

    private const int SecondsPerMinute = 60;
    private const int SupportableListSize = 30;
    private const int SupportTypeOther = 1;

    /// <summary>Price and minutes used when the acceleration table has no row.</summary>
    private const long DefaultAccelerationUnit = 60;

    private DbSet<UnsealingSlot> Set => db.Set<UnsealingSlot>();

    public Task<List<UnsealingSlot>> ListAsync(long characterId)
    {
        return Set
            .Where(s => s.CharacterId == characterId)
            .OrderBy(s => s.Slot)
            .ToListAsync();
    }

    public Task<UnsealingSlot?> FindAsync(long characterId, int slot)
    {
        return Set.FirstOrDefaultAsync(s => s.CharacterId == characterId && s.Slot == slot);
    }

    public CsvRow? Rule(int itemIndex)
    {
        var unsealingType = itemOps.Def(itemIndex)?.Int("UnsealingType") ?? 0;

        return itemOps.Table("ITEM_UNSEALING").Find("UnsealingType", unsealingType);
    }

    public static long Remaining(UnsealingSlot slot)
    {
        return Math.Max(0, slot.StartTime + slot.Duration - slot.AccelerateSeconds - UnixTime.Now);
    }

    public static unsealing_data View(UnsealingSlot slot)
    {
        return new unsealing_data
        {
            Slot = slot.Slot,
            ItemIndex = slot.ItemIndex,
            StartTimeT = slot.StartTime,
            SupportCount = slot.SupportCount,
            TotalAccelerateTime = slot.AccelerateSeconds,
            IsSupportable = slot.IsSupportable,
            MaxSupportCount = MaxSupportCount,
        };
    }

    public async Task<(int Result, UnsealingSlot? Slot)> RegisterAsync(long characterId, ulong itemUid, int slot, ItemChanges changes)
    {
        if (slot < 0 || slot > MaxSlots)
        {
            return (ItemOpsService.ErrFailed, null);
        }

        if (await FindAsync(characterId, slot) is not null)
        {
            return (ItemOpsService.ErrState, null);
        }

        var item = await itemOps.FindAsync(characterId, itemUid);
        if (item is null)
        {
            return (ItemOpsService.ErrNotFound, null);
        }

        var rule = Rule(item.ItemIndex);
        if (rule is null)
        {
            return (ItemOpsService.ErrState, null);
        }

        var itemIndex = item.ItemIndex;
        var cost = ItemOpsService.Cost(rule, "NeedCostId", "NeedCostValue");

        var result = await itemOps.ChargeAsync(characterId, changes, costs: cost, uids: [(itemUid, 1)]);
        if (result != ItemOpsService.Ok)
        {
            return (result, null);
        }

        var unsealing = new UnsealingSlot
        {
            CharacterId = characterId,
            Slot = slot,
            ItemIndex = itemIndex,
            StartTime = UnixTime.Now,
            Duration = rule.Int("UnsealingTime") * SecondsPerMinute,
        };
        Set.Add(unsealing);

        return (ItemOpsService.Ok, unsealing);
    }

    /// <summary>Collect a finished slot: open the item like a box (or give the item itself).</summary>
    public async Task<int> CollectAsync(long characterId, UnsealingSlot slot, ItemChanges changes)
    {
        if (Remaining(slot) > 0)
        {
            return ItemOpsService.ErrState;
        }

        var definition = itemOps.Def(slot.ItemIndex);
        var character = await itemOps.CharacterAsync(characterId);
        var classId = character?.ClassId ?? 1;

        var opened = definition is not null
            && await itemOps.OpenBoxAsync(characterId, classId, definition, 1, 0, changes);
        if (!opened)
        {
            await itemOps.GiveItemAsync(characterId, slot.ItemIndex, 1, changes);
        }

        Set.Remove(slot);
        await playData.TrackAsync(null, characterId, PlayDataEvents.Unsealed());

        return ItemOpsService.Ok;
    }

    /// <summary>Accelerate by minutes, paying either an acceleration item (by uid) or the ITEM_UNSEALING_ACCELERATION currency.</summary>
    public async Task<int> AccelerateAsync(
        long characterId,
        UnsealingSlot slot,
        bool useItem,
        int count,
        ulong itemUid,
        ItemChanges changes)
    {
        count = Math.Max(1, count);
        var accelerations = itemOps.Table("ITEM_UNSEALING_ACCELERATION").Rows;

        CsvRow? row;
        if (useItem)
        {
            var item = await itemOps.FindAsync(characterId, itemUid);
            row = item is null ? null : accelerations.FirstOrDefault(r => r.Int("ItemId") == item.ItemIndex);
        }
        else
        {
            row = accelerations.FirstOrDefault();
        }

        if (row is null)
        {
            return ItemOpsService.ErrNotFound;
        }

        var minutes = row.Int("AccelerationTime") * count;

        var result = useItem
            ? await itemOps.ChargeAsync(characterId, changes, uids: [(itemUid, count)])
            : await itemOps.ChargeAsync(
                characterId,
                changes,
                costs: [(row.Int("NeedCostId"), row.Long("NeedCostValue") * count)]);

        if (result != ItemOpsService.Ok)
        {
            return result;
        }

        slot.AccelerateSeconds += minutes * SecondsPerMinute;

        return ItemOpsService.Ok;
    }

    /// <summary>
    /// Accelerate by paying currency directly: <paramref name="value"/> of the ITEM_UNSEALING_ACCELERATION currency
    /// (<paramref name="costType"/> 0 or that currency), one minute per price unit.
    /// </summary>
    public async Task<int> AcceleratePointAsync(
        long characterId,
        UnsealingSlot slot,
        int costType,
        int value,
        ItemChanges changes)
    {
        var row = itemOps.Table("ITEM_UNSEALING_ACCELERATION").Rows.FirstOrDefault();
        var priceType = row?.Int("NeedCostId") ?? 0;
        if (value <= 0 || priceType <= 0)
        {
            return ItemOpsService.ErrFailed;
        }

        if (costType != 0 && costType != priceType)
        {
            return ItemOpsService.ErrCost;
        }

        var result = await itemOps.ChargeAsync(characterId, changes, costs: [(priceType, value)]);
        if (result != ItemOpsService.Ok)
        {
            return result;
        }

        var seconds = value / PricePerMinute(row) * SecondsPerMinute;
        slot.AccelerateSeconds += (int)Math.Min(int.MaxValue / 2, seconds);

        return ItemOpsService.Ok;
    }

    /// <summary>Currency cost to finish a slot now (rounded up to whole minutes).</summary>
    public long FinishCost(UnsealingSlot slot)
    {
        var row = itemOps.Table("ITEM_UNSEALING_ACCELERATION").Rows.FirstOrDefault();
        var minutesLeft = (Remaining(slot) + SecondsPerMinute - 1) / SecondsPerMinute;

        return minutesLeft * PricePerMinute(row);
    }

    /// <summary>Supportable slots of other characters.</summary>
    public Task<List<UnsealingSlot>> SupportableAsync(long characterId)
    {
        return Set
            .Where(s => s.CharacterId != characterId && s.IsSupportable && s.SupportCount < MaxSupportCount)
            .OrderBy(s => s.StartTime)
            .Take(SupportableListSize)
            .ToListAsync();
    }

    public void Support(UnsealingSlot slot)
    {
        var decreaseMinutes = Rule(slot.ItemIndex)?.Int("SupportDecreaseTime") ?? 0;

        slot.SupportCount++;
        slot.AccelerateSeconds += decreaseMinutes * SecondsPerMinute;
    }

    public static unsealing_support_data SupportView(UnsealingSlot slot)
    {
        return new unsealing_support_data
        {
            UnsealingUserUid = slot.CharacterId,
            SupportType = SupportTypeOther,
            Slot = slot.Slot,
            ItemIndex = slot.ItemIndex,
            SupportCount = slot.SupportCount,
            MaxSupportCount = MaxSupportCount,
        };
    }

    public Task SaveAsync() => db.SaveChangesAsync();

    private static long PricePerMinute(CsvRow? accelerationRow)
    {
        var price = accelerationRow?.Long("NeedCostValue") ?? DefaultAccelerationUnit;
        var minutes = Math.Max(1, accelerationRow?.Long("AccelerationTime") ?? DefaultAccelerationUnit);

        return Math.Max(1, price / minutes);
    }
}
