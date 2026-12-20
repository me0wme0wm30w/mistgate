using Mistgate.Domain.Content;
using Mistgate.Game.Characters;
using Mistgate.Game.Rewards;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.UserEvents;

/// <summary>Bingo user event (USER_EVENT_BINGO / _REWARD): card, number calls (random or golden key), number / line rewards.</summary>
public sealed class BingoEventService(GameTables data, RewardService rewards, ContentProgressService progress)
{
    public const int BingoCells = 25;

    private const string BingoTable = "USER_EVENT_BINGO";
    private const string RewardTable = "USER_EVENT_BINGO_REWARD";

    private const int RewardTypeNumber = 1;
    private const int RewardTypeLine = 2;
    private const int RewardTypeLineCount = 3;

    public CsvRow? BingoDef(long eventId)
    {
        var table = data.Table(BingoTable);

        return table.Find("EventId", eventId) ?? table.Rows.FirstOrDefault();
    }

    public async Task<(int[] Card, List<int> Calls, ContentProgress Row, ContentProgress CallRow)> BingoAsync(
        long characterId,
        long eventId)
    {
        var cardRow = await progress.GetAsync(characterId, ContentKinds.Bingo, eventId);
        var callRow = await progress.GetAsync(characterId, ContentKinds.BingoCalls, eventId);

        var card = ContentProgressService.Ints(cardRow.Data);
        var calls = ContentProgressService.Ints(callRow.Data).ToList();

        return (card, calls, cardRow, callRow);
    }

    public async Task<(int Result, int[] Card)> CreateBingoCardAsync(long characterId, long eventId)
    {
        var (card, _, cardRow, _) = await BingoAsync(characterId, eventId);
        if (card.Length == BingoCells)
        {
            return ((int)PacketError.UserEventAlreadyCreateBingoCard, card);
        }

        var numbers = Enumerable.Range(1, BingoCells)
            .OrderBy(_ => Random.Shared.Next())
            .ToArray();

        cardRow.Data = ContentProgressService.Join(numbers);
        ContentProgressService.Touch(cardRow);
        await progress.SaveAsync();

        return (0, numbers);
    }

    public async Task<List<_limit_item_data>> BingoLimitAsync(long characterId, long eventId)
    {
        var definition = BingoDef(eventId);
        if (definition is null)
        {
            return [];
        }

        var eventItemId = definition.Long("EventItemId");
        var balance = await rewards.BalanceAsync(characterId, eventItemId);

        var limit = new _limit_item_data
        {
            ItemIndex = (int)eventItemId,
            ItemCount = (int)balance,
            ItemMaxLimit = definition.Int("LimitCountValue"),
        };

        return [limit];
    }

    public int Lines(int[] card, List<int> calls)
    {
        return data.Table(RewardTable).Rows.Count(reward =>
            reward.Int("BingoType") == RewardTypeLine
            && LineDone(card, calls, RewardService.Longs(reward, "BingoCondition")));
    }

    /// <summary>Call a number (random, or the one at <paramref name="position"/> for the golden key) and grant number + line rewards.</summary>
    public async Task<(int Result, RewardBag Bag, List<int> Calls)> BingoCallAsync(
        long characterId,
        long eventId,
        int? position)
    {
        var bag = new RewardBag();
        var definition = BingoDef(eventId);
        var (card, calls, cardRow, callRow) = await BingoAsync(characterId, eventId);

        if (definition is null || card.Length != BingoCells)
        {
            return ((int)PacketError.UserEventNotFoundData, bag, calls);
        }

        var uncalled = card.Where(number => !calls.Contains(number)).ToList();
        if (uncalled.Count == 0)
        {
            return ((int)PacketError.UserEventAlreadyPickAllNumbers, bag, calls);
        }

        var (result, number) = position is { } chosenPosition
            ? await CallChosenAsync(characterId, definition, card, calls, callRow, chosenPosition, bag)
            : await CallRandomAsync(characterId, definition, uncalled, bag);

        if (result != 0)
        {
            return (result, bag, calls);
        }

        calls.Add(number);
        callRow.Value++;
        callRow.Data = ContentProgressService.Join(calls);
        ContentProgressService.Touch(callRow);

        await GrantNumberRewardsAsync(characterId, number, bag);
        await GrantLineRewardsAsync(characterId, card, calls, cardRow, bag);
        ContentProgressService.Touch(cardRow);

        await rewards.SaveAsync();

        return (0, bag, calls);
    }

    /// <summary>Cumulative line rewards (condition = line count).</summary>
    public async Task<(int Result, RewardBag Bag)> BingoLineRewardAsync(long characterId, long eventId)
    {
        var bag = new RewardBag();
        var (card, calls, cardRow, _) = await BingoAsync(characterId, eventId);
        var lines = Lines(card, calls);
        var grantedAny = false;

        var lineCountRewards = data.Table(RewardTable).Rows
            .Where(reward => reward.Int("BingoType") == RewardTypeLineCount);

        foreach (var reward in lineCountRewards)
        {
            var rewardBit = 1L << reward.Int("RewardIndex");
            var alreadyGranted = (cardRow.Value2 & rewardBit) != 0;
            var requiredLines = RewardService.Longs(reward, "BingoCondition").FirstOrDefault();

            if (alreadyGranted || requiredLines > lines)
            {
                continue;
            }

            await GrantRewardRowAsync(characterId, reward, bag);
            cardRow.Value2 |= rewardBit;
            grantedAny = true;
        }

        if (!grantedAny)
        {
            return ((int)PacketError.UserEventReceiveAllAvailableLineBingoRewards, bag);
        }

        ContentProgressService.Touch(cardRow);
        await rewards.SaveAsync();

        return (0, bag);
    }

    private static bool LineDone(int[] card, List<int> calls, long[] positions)
    {
        return positions.Length > 0
            && positions.All(position => position >= 1 && position <= card.Length && calls.Contains(card[position - 1]));
    }

    /// <summary>Golden key call: the number at the chosen position, paid at the price of the next purchase.</summary>
    private async Task<(int Result, int Number)> CallChosenAsync(
        long characterId,
        CsvRow definition,
        int[] card,
        List<int> calls,
        ContentProgress callRow,
        int position,
        RewardBag bag)
    {
        var cellIndex = position >= 1 && position <= BingoCells ? position - 1 : Math.Clamp(position, 0, BingoCells - 1);
        var number = card[cellIndex];

        if (calls.Contains(number))
        {
            return ((int)PacketError.UserEventInvalidBingoIndex, number);
        }

        var prices = RewardService.Longs(definition, "PurchasePrice");
        var purchaseLimit = definition.Int("LimitCountValue");

        if (callRow.Value >= purchaseLimit && purchaseLimit > 0)
        {
            return ((int)PacketError.UserEventMaximumNumberOfPurchasesReached, number);
        }

        var price = prices.Length == 0 ? 0 : prices[Math.Min((int)callRow.Value2, prices.Length - 1)];
        if (!await rewards.SpendAsync(characterId, definition.Long("PurchaseMoneyId"), price, bag))
        {
            return ((int)PacketError.UserEventNotEnoughCost, number);
        }

        callRow.Value2++;

        return (0, number);
    }

    /// <summary>Normal call: pays the event item and draws one of the uncalled numbers.</summary>
    private async Task<(int Result, int Number)> CallRandomAsync(
        long characterId,
        CsvRow definition,
        List<int> uncalled,
        RewardBag bag)
    {
        var itemCost = Math.Max(1, definition.Long("ItemNeed"));
        if (!await rewards.SpendAsync(characterId, definition.Long("EventItemId"), itemCost, bag))
        {
            return ((int)PacketError.UserEventNotEnoughMeterial, 0);
        }

        return (0, uncalled[Random.Shared.Next(uncalled.Count)]);
    }

    private async Task GrantNumberRewardsAsync(long characterId, int number, RewardBag bag)
    {
        var numberRewards = data.Table(RewardTable).Rows
            .Where(reward => reward.Int("BingoType") == RewardTypeNumber && reward.Int("RewardIndex") == number);

        foreach (var reward in numberRewards)
        {
            await GrantRewardRowAsync(characterId, reward, bag);
        }
    }

    /// <summary>Grants every completed line once; granted lines are remembered as bits of the card row.</summary>
    private async Task GrantLineRewardsAsync(
        long characterId,
        int[] card,
        List<int> calls,
        ContentProgress cardRow,
        RewardBag bag)
    {
        var lineRewards = data.Table(RewardTable).Rows
            .Where(reward => reward.Int("BingoType") == RewardTypeLine);

        foreach (var reward in lineRewards)
        {
            var rewardBit = 1L << reward.Int("RewardIndex");
            var alreadyGranted = (cardRow.Value & rewardBit) != 0;

            if (alreadyGranted || !LineDone(card, calls, RewardService.Longs(reward, "BingoCondition")))
            {
                continue;
            }

            await GrantRewardRowAsync(characterId, reward, bag);
            cardRow.Value |= rewardBit;
        }
    }

    private Task GrantRewardRowAsync(long characterId, CsvRow reward, RewardBag bag)
    {
        return rewards.GrantAsync(
            characterId,
            reward.Long("RewardId"),
            reward.Long("RewardCount"),
            bag,
            reward.Int("RewardType"));
    }
}
