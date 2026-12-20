using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Mistgate.Config;
using Mistgate.Domain.Items;
using Mistgate.Game.Items;
using Mistgate.Game.Rolls;
using Mistgate.GameData;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Rewards;

/// <summary>
/// Grants and costs expressed the way the content tables express them: a cost/reward id that is either a MONEY id
/// (currency, small number) or an ITEM id, plus UI_SHOP_ITEM_PACKAGE bundles. Everything that changes is recorded in a
/// <see cref="RewardBag"/>. Call <see cref="SaveAsync"/> before building item views.
/// Bag full: an item that needs a new slot when every backpack slot (InventoryCapacity.BaseSlots + bought slots)
/// is taken goes to <see cref="RewardBag.Mailed"/> instead and is sent by system mail (MAIL_PRESET
/// SYSTEM_DATA.Mail_Inven_Full_System) once the request's changes are saved, like the official server
/// (<see cref="ServerConfig.MailOnFullBag"/>).
/// </summary>
public sealed class RewardService
{
    /// <summary>Reward/cost type column values used by the tables: 1 = money, 2 = item.</summary>
    public const int TypeMoney = 1, TypeItem = 2;

    private const int MaxMoneyId = 100000;
    private const int MaxNonStackableGrant = 100;
    private const int MaxPackageRewards = 30;

    private static readonly ConcurrentDictionary<int, int[]> UseIndex = new();
    private static ILookup<int, int>? _itemsByUseId;

    private readonly GameDbContext db;
    private readonly InventoryService inventory;
    private readonly GameTables data;
    private readonly ServerConfig config;
    private readonly BackpackSpace backpack;
    private readonly BagOverflowMail overflowMail;

    public RewardService(
        GameDbContext db,
        InventoryService inventory,
        GameTables data,
        IServiceScopeFactory scopes,
        ServerConfig config,
        ILogger<RewardService> log)
    {
        this.db = db;
        this.inventory = inventory;
        this.data = data;
        this.config = config;
        backpack = new BackpackSpace(db);
        overflowMail = new BagOverflowMail(data, scopes, log);

        db.SavedChanges += (_, _) => overflowMail.Flush(OverflowPresetId);
    }

    /// <summary>MAIL_PRESET used for bag-full mails of this request (0 = SYSTEM_DATA.Mail_Inven_Full_System); shops use Mail_SHOP_Inven_Full_System.</summary>
    public int OverflowPresetId { get; set; }

    /// <summary>MONEY ids (see Game.Costs.MoneyId; there is no id 1) are small; anything else is an ITEM id.</summary>
    public static bool IsMoney(long id) => id > 1 && id < MaxMoneyId;

    public CsvTable Table(string name) => data.Table(name);

    public async Task<int> ClassIdAsync(long characterId)
    {
        var classId = await db.Characters
            .AsNoTracking()
            .Where(character => character.Id == characterId)
            .Select(character => (int?)character.ClassId)
            .FirstOrDefaultAsync();

        return classId ?? 1;
    }

    public async Task<int> LevelAsync(long characterId)
    {
        var level = await db.Characters
            .AsNoTracking()
            .Where(character => character.Id == characterId)
            .Select(character => (int?)character.Level)
            .FirstOrDefaultAsync();

        return level ?? 1;
    }

    public async Task<long> BalanceAsync(long characterId, long id)
    {
        if (id <= 0)
        {
            return 0;
        }

        if (IsMoney(id))
        {
            var currency = await inventory.CurrencyAsync(characterId, (int)id);
            return currency.Amount;
        }

        return await ItemCountAsync(characterId, (int)id);
    }

    public async Task<long> ItemCountAsync(long characterId, int itemIndex)
    {
        var stacks = await StacksAsync(characterId, itemIndex);

        return stacks.Sum(item => (long)item.StackCount);
    }

    /// <summary>The item id itself plus every ITEM whose UseId equals it.</summary>
    public int[] ItemsOfUse(int id)
    {
        return UseIndex.GetOrAdd(id, useId =>
        {
            _itemsByUseId ??= data.Table("ITEM").Rows
                .Where(row => row.Int("UseId") > 0)
                .ToLookup(row => row.Int("UseId"), row => row.Int("ItemId"));

            return _itemsByUseId[useId].Append(useId).Distinct().ToArray();
        });
    }

    /// <summary>ITEM.UseId of an item (or the id itself).</summary>
    public int UseIdOf(int itemIndex)
    {
        var useId = inventory.Def(itemIndex)?.Int("UseId") ?? 0;

        return useId > 0 ? useId : itemIndex;
    }

    /// <summary>Grant a reward. <paramref name="rewardType"/>: 1 money, 2 item, 0 = infer from the id.</summary>
    public async Task GrantAsync(long characterId, long id, long count, RewardBag bag, int rewardType = 0)
    {
        if (id <= 0 || count <= 0)
        {
            return;
        }

        var isMoney = rewardType == TypeMoney || (rewardType != TypeItem && IsMoney(id));
        if (isMoney)
        {
            await GrantMoneyAsync(characterId, (int)id, count, bag);
            return;
        }

        var itemIndex = (int)id;
        if (inventory.Def(itemIndex) is null)
        {
            return;
        }

        var granted = inventory.IsStackable(itemIndex)
            ? await GrantStackableAsync(characterId, itemIndex, count, bag)
            : await GrantSingleItemsAsync(characterId, itemIndex, count, bag);

        if (!granted)
        {
            return;
        }

        var summary = bag.Granted.FirstOrDefault(info => info.Itemindex == itemIndex);
        if (summary is null)
        {
            bag.Granted.Add(new _simple_item_info { Itemindex = itemIndex, Itemcount = (int)count });
        }
        else
        {
            summary.Itemcount += (int)count;
        }
    }

    /// <summary>Use the MAIL_PRESET named by a SYSTEM_DATA column for this request's bag-full mails; returns the preset id.</summary>
    public int UseOverflowPreset(string systemColumn)
    {
        OverflowPresetId = data.Table("SYSTEM_DATA").Rows.FirstOrDefault()?.Int(systemColumn) ?? 0;

        return OverflowPresetId;
    }

    /// <summary>Free backpack slots, counting the not yet saved additions / removals of this request.</summary>
    public async Task<int> FreeSlotsAsync(long characterId)
    {
        if (!config.MailOnFullBag)
        {
            return int.MaxValue;
        }

        return await backpack.FreeSlotsAsync(characterId);
    }

    /// <summary>
    /// Spend a cost (money id or item id); a row without a cost (no id, zero amount) is paid, a negative amount never is.
    /// Returns false (nothing spent) when the balance is insufficient.
    /// </summary>
    public async Task<bool> SpendAsync(long characterId, long id, long amount, RewardBag bag)
    {
        if (id <= 0 || amount <= 0)
        {
            return amount >= 0;
        }

        if (IsMoney(id))
        {
            var currency = await inventory.AddCurrencyAsync(characterId, (int)id, -amount);
            if (currency is null)
            {
                return false;
            }

            bag.Cost(currency);
            return true;
        }

        var stacks = await StacksAsync(characterId, (int)id);
        if (stacks.Sum(item => (long)item.StackCount) < amount)
        {
            return false;
        }

        var remaining = amount;
        foreach (var stack in stacks)
        {
            if (remaining <= 0)
            {
                break;
            }

            var take = (int)Math.Min(remaining, stack.StackCount);
            inventory.Consume(stack, take);
            bag.AddConsumed(stack);
            remaining -= take;
        }

        return true;
    }

    /// <summary>Consume from a specific item instance.</summary>
    public async Task<bool> SpendUidAsync(long characterId, long itemUid, int count, RewardBag bag)
    {
        var item = await inventory.FindAsync(characterId, itemUid);
        if (item is null || !inventory.Consume(item, Math.Max(1, count)))
        {
            return false;
        }

        bag.AddConsumed(item);

        return true;
    }

    /// <summary>Grant a UI_SHOP_ITEM_PACKAGE bundle (per-class id vectors pick the character's class).</summary>
    public async Task<bool> GrantPackageAsync(long characterId, long packageId, int times, RewardBag bag)
    {
        var package = data.Table("UI_SHOP_ITEM_PACKAGE").Find("ShopPackageId", packageId);
        if (package is null)
        {
            return false;
        }

        var classId = await ClassIdAsync(characterId);

        for (var slot = 1; slot <= MaxPackageRewards; slot++)
        {
            var type = package.Int($"RewardType{slot}");
            if (type == 0)
            {
                if (package[$"RewardType{slot}"] == "")
                {
                    break;
                }

                continue;
            }

            var classIds = Longs(package, $"RewardId{slot}");
            if (classIds.Length == 0)
            {
                continue;
            }

            var rewardId = classIds[Math.Clamp(classId - 1, 0, classIds.Length - 1)];
            var value = package.Long($"RewardValue{slot}");

            await GrantAsync(characterId, rewardId, value * Math.Max(1, times), bag, type);
        }

        return true;
    }

    public Task SaveAsync() => db.SaveChangesAsync();

    /// <summary>"(a,b,c)" or "a" -> longs (CsvRow.Vector is float and loses precision on item ids).</summary>
    public static long[] Longs(CsvRow row, string column)
    {
        return row[column]
            .Trim('(', ')', ' ')
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => long.TryParse(part.Trim(), out var value) ? value : 0)
            .ToArray();
    }

    /// <summary>Weighted random pick (weights &lt;= 0 are skipped); null when nothing is pickable.</summary>
    public static T? Pick<T>(IReadOnlyList<T> items, Func<T, long> weight) where T : class
    {
        var index = WeightedRoll.Index(items, weight, ZeroWeightFallback.Uniform);

        return index < 0 ? null : items[index];
    }

    /// <summary>
    /// Stacks satisfying an item requirement. <paramref name="itemIndex"/> may be an ITEM id or an ITEM.UseId
    /// (material group id used by NeedUse columns); exact item ids are consumed first.
    /// </summary>
    private async Task<List<InventoryItem>> StacksAsync(long characterId, int itemIndex)
    {
        var itemIds = ItemsOfUse(itemIndex);

        var items = await db.Items
            .Where(item => item.CharacterId == characterId
                && itemIds.Contains(item.ItemIndex)
                && !item.IsEquipped
                && !item.IsLocked)
            .ToListAsync();

        return items
            .Where(item => db.Entry(item).State != EntityState.Deleted && item.StackCount > 0)
            .OrderBy(item => item.ItemIndex == itemIndex ? 0 : 1)
            .ThenBy(item => item.StackCount)
            .ToList();
    }

    private async Task GrantMoneyAsync(long characterId, int moneyId, long count, RewardBag bag)
    {
        var currency = await inventory.AddCurrencyAsync(characterId, moneyId, count);
        if (currency is not null)
        {
            bag.Cost(currency);
        }

        var granted = bag.GrantedCosts.FirstOrDefault(cost => cost.CostType == moneyId);
        if (granted is null)
        {
            bag.GrantedCosts.Add(new _reward_cost_info { CostType = moneyId, Value = count });
        }
        else
        {
            granted.Value += count;
        }
    }

    /// <summary>Adds to a stack; returns false when the whole grant went to the bag-full mail instead.</summary>
    private async Task<bool> GrantStackableAsync(long characterId, int itemIndex, long count, RewardBag bag)
    {
        var stackCount = (int)Math.Min(count, int.MaxValue);

        var pending = bag.Items.FirstOrDefault(item => item.ItemIndex == itemIndex && !item.IsEquipped);
        if (pending is not null)
        {
            pending.StackCount += stackCount;
            await inventory.CountObtainedAsync(characterId, itemIndex, stackCount);
            return true;
        }

        if (!await backpack.HasStackAsync(characterId, itemIndex) && await FreeSlotsAsync(characterId) <= 0)
        {
            overflowMail.Add(characterId, itemIndex, stackCount, bag);
            return false;
        }

        bag.AddItem(await inventory.AddItemAsync(characterId, itemIndex, stackCount));

        return true;
    }

    /// <summary>One slot per item; whatever does not fit goes to the bag-full mail.</summary>
    private async Task<bool> GrantSingleItemsAsync(long characterId, int itemIndex, long count, RewardBag bag)
    {
        var freeSlots = await FreeSlotsAsync(characterId);
        var total = (int)Math.Min(count, MaxNonStackableGrant);

        for (var granted = 0; granted < total; granted++)
        {
            if (granted >= freeSlots)
            {
                overflowMail.Add(characterId, itemIndex, total - granted, bag);
                break;
            }

            bag.AddItem(await inventory.AddItemAsync(characterId, itemIndex, 1));
        }

        return true;
    }
}
