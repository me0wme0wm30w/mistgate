using Mistgate.Domain.Content;
using Mistgate.Game.Characters;
using Mistgate.Game.Items;
using Mistgate.Game.Rewards;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.Growth;

/// <summary>
/// Scripture hall collections (SCRIPTUREHALL_COLLECTION, one row per class and PhaseGroupId with up to 5 material
/// slots ItemUseId0N/ItemCount0N and rewards). Registered counts persist (kind scripture, Data = 5 slot counts,
/// Value = complete, Value2 = rewarded).
/// </summary>
public sealed class ScripturehallService(
    GameTables data,
    RewardService rewards,
    ContentProgressService progress,
    InventoryService inventory)
{
    public const int Slots = 5;

    private const int RewardColumns = 4;

    public async Task<CsvRow?> CollectionAsync(long characterId, int phaseGroupId)
    {
        var classId = await rewards.ClassIdAsync(characterId);
        var rows = data.Table("SCRIPTUREHALL_COLLECTION").Where("PhaseGroupId", phaseGroupId).ToList();

        return rows.FirstOrDefault(row => row.Int("ClassId") == classId)
            ?? rows.FirstOrDefault(row => row.Int("ClassId") == 0)
            ?? rows.FirstOrDefault();
    }

    public static int[] Counts(ContentProgress collection)
    {
        var stored = ContentProgressService.Ints(collection.Data);

        return Enumerable.Range(0, Slots).Select(slot => stored.ElementAtOrDefault(slot)).ToArray();
    }

    public static List<_scripturehall_item_slot> SlotViews(CsvRow row, int[] counts)
    {
        return Enumerable.Range(1, Slots)
            .Where(slot => row.Long($"ItemUseId0{slot}") > 0)
            .Select(slot => new _scripturehall_item_slot
            {
                ItemUseId = (int)row.Long($"ItemUseId0{slot}"),
                ItemCount = counts[slot - 1],
            })
            .ToList();
    }

    public async Task<List<_scripturehall_data>> AllAsync(long characterId)
    {
        var views = new List<_scripturehall_data>();

        foreach (var collection in await progress.ListAsync(characterId, ContentKinds.Scripturehall))
        {
            var row = await CollectionAsync(characterId, (int)collection.Key);
            if (row is null)
            {
                continue;
            }

            var view = new _scripturehall_data
            {
                PhaseGroupId = (int)collection.Key,
                IsComplate = collection.Value > 0,
                IsReward = collection.Value2 > 0,
            };
            view.SlotList.AddRange(SlotViews(row, Counts(collection)));
            views.Add(view);
        }

        return views;
    }

    public async Task<(int Result, bool Complete, List<_scripturehall_item_slot> Slots, RewardBag Bag)> RegisterAsync(
        long characterId,
        int phaseGroupId,
        IEnumerable<_scripturehall_collection_register> regs)
    {
        var bag = new RewardBag();

        var row = await CollectionAsync(characterId, phaseGroupId);
        if (row is null)
        {
            return ((int)PacketError.CollectionNotResisterSlot, false, [], bag);
        }

        var collection = await progress.GetAsync(characterId, ContentKinds.Scripturehall, phaseGroupId);
        var counts = Counts(collection);
        if (collection.Value > 0)
        {
            return ((int)PacketError.ScripturehallAlreadyComplete, true, SlotViews(row, counts), bag);
        }

        foreach (var registration in regs)
        {
            var error = await RegisterSlotAsync(characterId, row, counts, registration, bag);
            if (error != 0)
            {
                return (error, false, SlotViews(row, counts), bag);
            }
        }

        var complete = Enumerable.Range(1, Slots)
            .All(slot => row.Long($"ItemUseId0{slot}") <= 0 || counts[slot - 1] >= row.Int($"ItemCount0{slot}"));

        collection.Data = ContentProgressService.Join(counts);
        collection.Value = complete ? 1 : 0;
        collection.Time = UnixTime.Now;
        ContentProgressService.Touch(collection);

        await rewards.SaveAsync();

        return (0, complete, SlotViews(row, counts), bag);
    }

    public async Task<(int Result, RewardBag Bag)> RewardAsync(long characterId, int phaseGroupId)
    {
        var bag = new RewardBag();

        var row = await CollectionAsync(characterId, phaseGroupId);
        var collection = await progress.FindAsync(characterId, ContentKinds.Scripturehall, phaseGroupId);
        if (row is null || collection is null || collection.Value == 0)
        {
            return ((int)PacketError.ScripturehallNotComplete, bag);
        }

        if (collection.Value2 > 0)
        {
            return ((int)PacketError.ScripturehallAlreadyReward, bag);
        }

        for (var column = 1; column <= RewardColumns; column++)
        {
            await rewards.GrantAsync(
                characterId,
                row.Long($"RewardId0{column}"),
                row.Long($"RewardCount0{column}"),
                bag,
                row.Int($"RewardType0{column}"));
        }

        collection.Value2 = 1;
        ContentProgressService.Touch(collection);
        await rewards.SaveAsync();

        return (0, bag);
    }

    /// <summary>Takes the registered item for one slot, up to what the slot still needs. Returns 0 or a PacketError.</summary>
    private async Task<int> RegisterSlotAsync(
        long characterId,
        CsvRow row,
        int[] counts,
        _scripturehall_collection_register registration,
        RewardBag bag)
    {
        var slot = registration.Slot;
        if (slot < 1 || slot > Slots)
        {
            return 0;
        }

        var needed = row.Int($"ItemCount0{slot}");
        var useId = row.Long($"ItemUseId0{slot}");
        var missing = needed - counts[slot - 1];

        if (missing <= 0)
        {
            return (int)PacketError.ScripturehallItemSlotAlreadyComplete;
        }

        if (useId <= 0)
        {
            return 0;
        }

        var item = await inventory.FindAsync(characterId, (long)registration.ItemUid);
        if (item is null || (item.ItemIndex != useId && rewards.UseIdOf(item.ItemIndex) != useId))
        {
            return (int)PacketError.CollectionNotResisterItem;
        }

        var take = Math.Min(Math.Max(1, registration.ItemCount), missing);
        if (!await rewards.SpendUidAsync(characterId, item.Id, take, bag))
        {
            return (int)PacketError.CollectionNotResisterItem;
        }

        counts[slot - 1] += take;

        return 0;
    }
}
