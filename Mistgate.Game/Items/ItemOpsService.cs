using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Characters;
using Mistgate.Domain.Items;
using Mistgate.Game.Costs;
using Mistgate.Game.Rolls;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Items;

/// <summary>
/// Shared building blocks for item-growth handlers (smelting, crafting, decks, pets, ...): table-driven material and
/// currency charging (all-or-nothing), reward granting (items, currencies, boxes), option rolls and full item views.
/// Changes are tracked on the scoped DbContext; call <see cref="SaveAsync"/> once at the end of the handler.
/// </summary>
public sealed class ItemOpsService(GameDbContext db, GameTables data, InventoryService inventory)
{
    public const int Ok = 0;

    // Refusals are answered with notice codes (shown to the player as a message), never with a critical code: those
    // end the player's game (docs/result-codes.md).

    /// <summary>Invalid request / generic failure: "Cannot be used right now. Please try again later."</summary>
    public const int ErrFailed = (int)PacketError.CommonTryAgainInAFewMinutes;

    /// <summary>Item or data row not found: "Cannot find the item."</summary>
    public const int ErrNotFound = (int)PacketError.ItemNotExistItem;

    /// <summary>Not enough material items: "Not enough materials."</summary>
    public const int ErrMaterial = (int)PacketError.ItemSmallMaterialCount;

    /// <summary>Not enough currency: "Not enough resources."</summary>
    public const int ErrCost = (int)PacketError.ItemSmallCostValue;

    /// <summary>Item is locked: "You cannot register locked materials."</summary>
    public const int ErrLocked = (int)PacketError.ItemLockItem;

    /// <summary>Already at the maximum level / grade: "It cannot be upgraded anymore."</summary>
    public const int ErrMax = (int)PacketError.ItemMaxLevel;

    /// <summary>Wrong state (not owned, not equipped, already done, conditions not met): "You cannot do that with this item."</summary>
    public const int ErrState = (int)PacketError.ItemMatchMaintype;

    /// <summary>The common currency (sell prices are paid in it).</summary>
    public const int CopperCostType = MoneyId.Copper;

    /// <summary>Rates in the tables are out of this many.</summary>
    private const int RateScale = 100000;

    private const int CurrencyRewardType = 2;

    /// <summary>Upper bound on non-stackable units created by one grant.</summary>
    private const int MaxUnstackedGrant = 100;

    public InventoryService Inv => inventory;

    public GameTables Data => data;

    public GameDbContext Db => db;

    public CsvTable Table(string name) => data.Table(name);

    public CsvRow? Def(int itemIndex) => inventory.Def(itemIndex);

    /// <summary>ITEM.UseId (the material group an item counts as), or the item id itself.</summary>
    public int UseIdOf(int itemIndex)
    {
        var useId = Def(itemIndex)?.Int("UseId") ?? 0;

        return useId > 0 ? useId : itemIndex;
    }

    /// <summary>
    /// True when <paramref name="item"/> satisfies a requirement for item id or use id <paramref name="id"/>.
    /// </summary>
    public bool Matches(InventoryItem item, int id) => item.ItemIndex == id || UseIdOf(item.ItemIndex) == id;

    /// <summary>Probability roll; <paramref name="per100k"/> is out of 100000 (the tables' rate unit).</summary>
    public static bool Roll(int per100k) =>
        per100k >= RateScale || (per100k > 0 && Random.Shared.Next(RateScale) < per100k);

    /// <summary>Weighted pick; returns -1 when nothing has weight.</summary>
    public static int Pick<T>(IReadOnlyList<T> items, Func<T, int> weight) =>
        WeightedRoll.Index(items, entry => weight(entry), ZeroWeightFallback.First);

    public Task<Character?> CharacterAsync(long id) => db.Characters.FirstOrDefaultAsync(character => character.Id == id);

    public Task<InventoryItem?> FindAsync(long characterId, ulong itemUid) =>
        inventory.FindAsync(characterId, (long)itemUid);

    /// <summary>
    /// Columns n = 1..count: <paramref name="idCol"/> / <paramref name="countCol"/> are format strings
    /// ("MaterialUse{0:00}Id").
    /// </summary>
    public static List<(int Id, long Count)> Pairs(CsvRow row, string idCol, string countCol, int count)
    {
        var pairs = new List<(int, long)>();

        for (var column = 1; column <= count; column++)
        {
            var id = row.Int(string.Format(CultureInfo.InvariantCulture, idCol, column));
            var amount = row.Long(string.Format(CultureInfo.InvariantCulture, countCol, column));

            if (id > 0 && amount > 0)
            {
                pairs.Add((id, amount));
            }
        }

        return pairs;
    }

    /// <summary>A single (type, amount) cost from two columns, or nothing when either is 0.</summary>
    public static List<(int Type, long Amount)> Cost(CsvRow row, string typeCol, string valueCol)
    {
        var type = row.Int(typeCol);
        var amount = row.Long(valueCol);

        return type > 0 && amount > 0 ? [(type, amount)] : [];
    }

    /// <summary>
    /// Verify then take everything in one go: materials by item id / use id, explicit items by uid and currencies.
    /// Nothing is changed unless all requirements are met. Returns <see cref="Ok"/> or an error code.
    /// </summary>
    public async Task<int> ChargeAsync(
        long characterId,
        ItemChanges changes,
        IEnumerable<(int Id, long Count)>? materials = null,
        IEnumerable<(int Type, long Amount)>? costs = null,
        IEnumerable<(ulong Uid, int Count)>? uids = null,
        ICollection<long>? exclude = null)
    {
        var planner = new ItemChargePlanner(this, characterId);

        var result = await planner.AddExplicitItemsAsync(uids);
        if (result != Ok)
        {
            return result;
        }

        result = await planner.AddMaterialsAsync(materials, exclude);
        if (result != Ok)
        {
            return result;
        }

        var currencies = (costs ?? [])
            .Where(cost => cost.Type > 0 && cost.Amount > 0)
            .GroupBy(cost => cost.Type)
            .Select(group => (Type: group.Key, Amount: group.Sum(cost => cost.Amount)))
            .ToList();

        foreach (var (type, amount) in currencies)
        {
            var balance = await inventory.CurrencyAsync(characterId, type);
            if (balance.Amount < amount)
            {
                return ErrCost;
            }
        }

        foreach (var (item, taken) in planner.Plan)
        {
            item.StackCount -= taken;
            if (item.StackCount <= 0)
            {
                inventory.Delete(item);
            }

            changes.AddStack(item);
        }

        foreach (var (type, amount) in currencies)
        {
            changes.AddCost(await inventory.AddCurrencyAsync(characterId, type, -amount));
            changes.Spent[type] = changes.Spent.GetValueOrDefault(type) + amount;
        }

        return Ok;
    }

    /// <summary>Give currency.</summary>
    public async Task GiveCostAsync(long characterId, int type, long amount, ItemChanges changes)
    {
        if (type <= 0 || amount <= 0)
        {
            return;
        }

        changes.AddCost(await inventory.AddCurrencyAsync(characterId, type, amount));
    }

    /// <summary>
    /// Give an item (stackables merge). Also used for equipment: every non-stackable unit becomes its own row.
    /// </summary>
    public async Task<InventoryItem?> GiveItemAsync(
        long characterId,
        int itemIndex,
        int count,
        ItemChanges changes,
        int smelting = 0,
        int acquisitionPath = 0)
    {
        if (itemIndex <= 0 || count <= 0 || Def(itemIndex) is null)
        {
            return null;
        }

        if (inventory.IsStackable(itemIndex))
        {
            return await GiveStackableAsync(characterId, itemIndex, count, changes, smelting, acquisitionPath);
        }

        InventoryItem? last = null;

        for (var unit = 0; unit < Math.Min(count, MaxUnstackedGrant); unit++)
        {
            last = await inventory.AddItemAsync(characterId, itemIndex, 1, acquisitionPath);
            last.SmeltingLevel = smelting;
            changes.Granted.Add(last);
        }

        return last;
    }

    /// <summary>Pick the entry for a class from a per-class tuple "(a,b,c,...)" (index = class id - 1).</summary>
    public static int ForClass(string raw, int classId)
    {
        var parts = raw
            .Trim('(', ')', ' ')
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (parts.Length == 0)
        {
            return 0;
        }

        var hasClassEntry = parts.Length > 1 && classId >= 1 && classId <= parts.Length;
        var entry = hasClassEntry ? parts[classId - 1] : parts[0];

        return int.TryParse(entry, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : 0;
    }

    /// <summary>Grant a table reward: type 1 = item (id may be a per-class tuple), type 2 = currency.</summary>
    public async Task GiveRewardAsync(
        long characterId,
        int classId,
        int rewardType,
        string rewardId,
        long value,
        ItemChanges changes,
        int smelting = 0)
    {
        var id = ForClass(rewardId, classId);
        if (id <= 0 || value <= 0)
        {
            return;
        }

        if (rewardType == CurrencyRewardType)
        {
            await GiveCostAsync(characterId, id, value, changes);
        }
        else
        {
            await GiveItemAsync(characterId, id, (int)Math.Min(value, int.MaxValue), changes, smelting);
        }
    }

    /// <summary>
    /// Open a box item's contents (ITEM.OpenboxRewardType 1 = ITEM_PACKAGE, 2 = ITEM_RANDOM_GET, 3 = ITEM_SELECT_GET).
    /// Returns false when the item is not a box.
    /// </summary>
    public Task<bool> OpenBoxAsync(
        long characterId, int classId, CsvRow definition, int count, int selectGetId, ItemChanges changes)
    {
        var opener = new ItemBoxOpener(this, characterId, classId, changes);

        return opener.OpenAsync(definition, count, selectGetId);
    }

    public static string EncodeOptions(IEnumerable<ItemOption> options) => ItemOptionCodec.Encode(options);

    public static List<ItemOption> DecodeOptions(string payload) => ItemOptionCodec.Decode(payload);

    /// <summary>
    /// Re-roll random options: keep the option types and re-roll values (50%..150%); items without options get two from
    /// ITEM_OPTION_RANDOM.
    /// </summary>
    public List<ItemOption> RollOptions(InventoryItem item, int minCount = 2)
    {
        return ItemOptionRoller.Roll(item, Table("ITEM_OPTION_RANDOM").Rows, minCount);
    }

    public static IEnumerable<ItemOptionInfo> OptionInfos(IEnumerable<ItemOption> options)
    {
        return ItemOptionCodec.Infos(options);
    }

    /// <summary>Item view including random options (call after SaveAsync for new items).</summary>
    public static _character_inven_item View(InventoryItem item)
    {
        var view = ItemViews.Item(item);
        view.RandomOptionList.AddRange(OptionInfos(item.RandomOptions));

        return view;
    }

    /// <summary>Item view including random options, passives and hole options.</summary>
    public async Task<_character_inven_item> ViewFullAsync(InventoryItem item)
    {
        var view = View(item);
        var extras = await db.Set<ItemExtraOption>().Where(extra => extra.ItemUid == item.Id).ToListAsync();

        foreach (var extra in extras.OrderBy(extra => extra.Slot))
        {
            ItemExtraOptionViews.Add(view, extra);
        }

        return view;
    }

    public List<_character_inven_item> Views(ItemChanges changes)
    {
        return changes.Granted
            .Where(IsTracked)
            .Distinct()
            .Select(View)
            .ToList();
    }

    public static _simple_item_info Simple(InventoryItem item, int count) =>
        new() { Itemindex = item.ItemIndex, Itemcount = count, ItemSmeltingLevel = item.SmeltingLevel };

    /// <summary>Push what a reply that does not carry them changed (see <see cref="ItemChangesPush"/>).</summary>
    public static Task PushAsync(PacketContext ctx, ItemChanges changes) => ItemChangesPush.SendAsync(ctx, changes);

    public Task SaveAsync() => db.SaveChangesAsync();

    private async Task<InventoryItem> GiveStackableAsync(
        long characterId,
        int itemIndex,
        int count,
        ItemChanges changes,
        int smelting,
        int acquisitionPath)
    {
        // Merge into a stack already granted in this unit of work so repeated grants share one row.
        var stack = db.Items.Local.FirstOrDefault(item =>
            item.CharacterId == characterId
            && item.ItemIndex == itemIndex
            && !item.IsEquipped
            && db.Entry(item).State != EntityState.Deleted);

        if (stack is not null)
        {
            stack.StackCount += count;
            await inventory.CountObtainedAsync(characterId, itemIndex, count);
        }
        else
        {
            stack = await inventory.AddItemAsync(characterId, itemIndex, count, acquisitionPath);
        }

        stack.SmeltingLevel = Math.Max(stack.SmeltingLevel, smelting);

        if (!changes.Granted.Contains(stack))
        {
            changes.Granted.Add(stack);
        }

        return stack;
    }

    private bool IsTracked(InventoryItem item)
    {
        var state = db.Entry(item).State;

        return state != EntityState.Detached && state != EntityState.Deleted;
    }
}
