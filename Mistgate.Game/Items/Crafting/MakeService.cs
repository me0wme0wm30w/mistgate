using Mistgate.Domain.Growth;
using Mistgate.Game.Achievements;
using Mistgate.Game.Growth;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.Items.Crafting;

/// <summary>
/// Crafting from ITEM_MAKE / ITEM_XDRACO_MAKE rows: charge materials (use ids) and costs per attempt, roll SuccessProbability,
/// grant ItemId x MakeCount (lucky bonus on LuckyProbability), fail rewards and per-recipe make counters. Every attempt
/// counts on the crafting play-data counters, or (NPC exchanges, <see cref="ExchangeAsync"/>) on the item exchange one.
/// </summary>
public sealed class MakeService(ItemOpsService itemOps, GrowthService growth, PlayDataService playData)
{
    private const int MaxMakeCount = 100;
    private const int MaterialSlots = 4;
    private const int CostSlots = 2;
    private const int FailRewardSlots = 4;
    private const int CertainSuccess = 100000;
    private const int DefaultClassId = 1;

    private const int AttemptFailed = 0;
    private const int AttemptMade = 1;
    private const int AttemptLucky = 2;

    public CsvRow? Recipe(int makeId) => itemOps.Table("ITEM_MAKE").Find("ItemMakeId", makeId);

    public CsvRow? XdracoRecipe(int makeId) => itemOps.Table("ITEM_XDRACO_MAKE").Find("ItemMakeId", makeId);

    /// <summary>An NPC item exchange: an ITEM_MAKE recipe that counts as an exchange rather than a craft.</summary>
    public async Task<MakeResult> ExchangeAsync(long characterId, CsvRow? row, int count, ItemChanges changes)
    {
        var outcome = await MakeAsync(characterId, row, count, changes, exchange: true);
        if (outcome.Result == ItemOpsService.Ok)
        {
            await playData.TrackAsync(null, characterId, PlayDataEvents.ItemExchanged(), outcome.Attempts.Count);
        }

        return outcome;
    }

    public async Task<MakeResult> MakeAsync(
        long characterId,
        CsvRow? row,
        int count,
        ItemChanges changes,
        string materialId = "MaterialUse{0:00}Id",
        string materialCount = "MaterialItem{0:00}Count",
        IEnumerable<(ulong Uid, int Count)>? extraUids = null,
        List<_reward>? failRewards = null,
        bool exchange = false)
    {
        if (row is null)
        {
            return new(ItemOpsService.ErrNotFound, [], 0);
        }

        count = Math.Clamp(count, 1, MaxMakeCount);

        var materials = ItemOpsService.Pairs(row, materialId, materialCount, MaterialSlots)
            .Select(material => (material.Id, material.Count * count))
            .ToList();
        var costs = Enumerable.Range(1, CostSlots)
            .SelectMany(slot => ItemOpsService.Cost(row, $"NeedCost{slot:00}Id", $"NeedCost{slot:00}Count"))
            .Select(cost => (cost.Type, cost.Amount * count))
            .ToList();

        var chargeResult = await itemOps.ChargeAsync(characterId, changes, materials, costs, extraUids);
        if (chargeResult != ItemOpsService.Ok)
        {
            return new(chargeResult, [], 0);
        }

        var character = await itemOps.CharacterAsync(characterId);
        var classId = character?.ClassId ?? DefaultClassId;
        var successChance = row["SuccessProbability"] == "" ? CertainSuccess : row.Int("SuccessProbability");
        var attempts = new List<int>();

        for (var attempt = 0; attempt < count; attempt++)
        {
            if (ItemOpsService.Roll(successChance))
            {
                var lucky = await GrantSuccessAsync(characterId, row, changes);
                attempts.Add(lucky ? AttemptLucky : AttemptMade);
            }
            else
            {
                attempts.Add(AttemptFailed);
                await GrantFailureAsync(characterId, classId, row, changes, failRewards);
            }
        }

        var made = attempts.Count(result => result != AttemptFailed);
        var makeCounter = await growth.GetAsync(characterId, GrowthKind.MakeCount, row.Int("ItemMakeId"));
        makeCounter.Level += made;
        makeCounter.Exp += count;

        await CountCraftAsync(characterId, row.Int("ItemId"), count, exchange);

        return new(ItemOpsService.Ok, attempts, made);
    }

    public Task SaveAsync() => itemOps.SaveAsync();

    /// <summary>Crafting attempts of an item on the crafting play-data counters (tracked: the caller saves).</summary>
    private Task CountCraftAsync(long characterId, int itemId, int attempts, bool exchange)
    {
        if (exchange)
        {
            return Task.CompletedTask;
        }

        var item = itemOps.Def(itemId);
        var events = PlayDataEvents.Crafted(
            item?.Int("MainType") ?? 0,
            item?.Int("SubType") ?? 0,
            item?.Int("Grade") ?? 0,
            item?.Int("Tier") ?? 0);

        return playData.TrackAsync(null, characterId, events, attempts);
    }

    /// <summary>Grants the crafted item and rolls the lucky bonus; returns whether the bonus hit.</summary>
    private async Task<bool> GrantSuccessAsync(long characterId, CsvRow row, ItemChanges changes)
    {
        await itemOps.GiveItemAsync(characterId, row.Int("ItemId"), Math.Max(1, row.Int("MakeCount")), changes);

        var luckyItemId = row.Int("LuckyBonusItemId");
        var lucky = luckyItemId > 0 && ItemOpsService.Roll(row.Int("LuckyProbability"));
        if (lucky)
        {
            await itemOps.GiveItemAsync(characterId, luckyItemId, Math.Max(1, row.Int("LuckyBonusCount")), changes);
        }

        return lucky;
    }

    private async Task GrantFailureAsync(
        long characterId,
        int classId,
        CsvRow row,
        ItemChanges changes,
        List<_reward>? failRewards)
    {
        var replaceItemId = row.Int("FailReplaceItemId");
        if (replaceItemId > 0)
        {
            await itemOps.GiveItemAsync(
                characterId,
                replaceItemId,
                Math.Max(1, row.Int("FailReplaceItemCount")),
                changes);
        }

        for (var slot = 1; slot <= FailRewardSlots; slot++)
        {
            var type = row.Int($"MakeFailReward{slot:00}Type");
            var itemId = row.Int($"MakeFailReward{slot:00}Id");
            var itemCount = row.Int($"MakeFailReward{slot:00}Count");
            if (itemId <= 0 || itemCount <= 0)
            {
                continue;
            }

            await itemOps.GiveRewardAsync(
                characterId,
                classId,
                type == 0 ? 1 : type,
                itemId.ToString(),
                itemCount,
                changes);
            failRewards?.Add(new _reward { ItemIndex = itemId, ItemCount = itemCount, IsFailReward = true });
        }
    }
}
