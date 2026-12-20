using Mistgate.Domain.Content;
using Mistgate.Game.Characters;
using Mistgate.Game.Rewards;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.UserEvents;

/// <summary>Roulette user event (USER_EVENT_ROULETTE / _REWARD): free / purchased spins, teleport turns, board and lap rewards.</summary>
public sealed class RouletteEventService(
    GameTables data,
    RewardService rewards,
    ContentProgressService progress,
    UserEventService events)
{
    /// <summary>Indexes into the roulette state array stored in ContentProgress.Data.</summary>
    private const int LapIndex = 0, FreeUsedIndex = 1, TeleportIndex = 2;

    private const int BoardRewardCategory = 1;
    private const int GoalRewardCategory = 2;

    public IEnumerable<CsvRow> RouletteDefs => data.Table("USER_EVENT_ROULETTE").Rows;

    public CsvRow? RouletteDef(long eventId) => data.Table("USER_EVENT_ROULETTE").Find("EventId", eventId);

    /// <summary>Roulette row; Data = "lap,freeUsedToday,teleportPending".</summary>
    public async Task<(ContentProgress Row, int[] State)> RouletteStateAsync(long characterId, long eventId)
    {
        var row = await progress.GetAsync(characterId, ContentKinds.Roulette, eventId);

        var state = ContentProgressService.Ints(row.Data);
        if (state.Length < 3)
        {
            state = [state.ElementAtOrDefault(LapIndex), 0, 0];
        }

        if (!ContentProgressService.SameDay(row.Time, UnixTime.Now))
        {
            state[FreeUsedIndex] = 0;
            row.Value2 = 0;
            row.Time = UnixTime.Now;
        }

        return (row, state);
    }

    public static int FreeTurns(CsvRow definition) => (int)RewardService.Longs(definition, "DailyMissionReward").Sum();

    public _user_event_roulette_info RouletteView(CsvRow definition, ContentProgress roulette, int[] state)
    {
        var userEvent = events.Event(definition.Int("EventId"));

        return new _user_event_roulette_info
        {
            EventId = definition.Int("EventId"),
            EventEndTime = userEvent is null ? 0 : UserEventService.Time(userEvent["CloseTime"]),
            LastBoardIndex = (int)roulette.Value,
            LastBoardCount = state[LapIndex],
            CanRouletteCount = Math.Max(0, FreeTurns(definition) - state[FreeUsedIndex]),
            UsePurchaseRouletteCount = (int)roulette.Value2,
            IsTeleportTurn = state[TeleportIndex] != 0,
        };
    }

    /// <summary>Spin (free turn or purchased), move, grant the landing cell; lap completion grants goal rewards (RewardCategory 2).</summary>
    public async Task<(int Result, RewardBag Board, RewardBag Goal, _user_event_roulette_info? Info)> RouletteTurnAsync(
        long characterId,
        long eventId,
        bool purchase,
        int? teleportTo)
    {
        var board = new RewardBag();
        var goal = new RewardBag();

        var definition = RouletteDef(eventId);
        if (definition is null)
        {
            return ((int)PacketError.UserEventNotFoundTableData, board, goal, null);
        }

        var (row, state) = await RouletteStateAsync(characterId, eventId);
        var boardSize = Math.Max(1, definition.Int("BoardIndexMaxNum"));

        var (error, target) = teleportTo is { } teleportCell
            ? Teleport(state, teleportCell, boardSize)
            : await SpinAsync(characterId, definition, row, state, purchase, board);

        if (error != 0)
        {
            return (error, board, goal, RouletteView(definition, row, state));
        }

        if (target > boardSize)
        {
            target -= boardSize;
            state[LapIndex]++;
            await GrantGoalAsync(characterId, definition, state[LapIndex], goal);
        }

        row.Value = target;
        await GrantBoardAsync(characterId, definition, state[LapIndex], target, board);

        row.Data = ContentProgressService.Join(state);
        ContentProgressService.Touch(row);
        await rewards.SaveAsync();

        return (0, board, goal, RouletteView(definition, row, state));
    }

    public async Task<List<_user_event_roulette_info>> RouletteAllAsync(long characterId)
    {
        var views = new List<_user_event_roulette_info>();

        foreach (var definition in RouletteDefs)
        {
            var userEvent = events.Event(definition.Int("EventId"));
            if (userEvent is not null && !UserEventService.IsOpen(userEvent))
            {
                continue;
            }

            var (row, state) = await RouletteStateAsync(characterId, definition.Int("EventId"));
            views.Add(RouletteView(definition, row, state));
        }

        return views;
    }

    private static (int Error, int Target) Teleport(int[] state, int cell, int boardSize)
    {
        if (state[TeleportIndex] == 0)
        {
            return ((int)PacketError.UserEventRouletteIsNotTeleportTurn, 0);
        }

        state[TeleportIndex] = 0;

        return (0, Math.Clamp(cell, 1, boardSize));
    }

    /// <summary>Uses a free or purchased spin and returns the board cell it reaches (past the board size on a new lap).</summary>
    private async Task<(int Error, int Target)> SpinAsync(
        long characterId,
        CsvRow definition,
        ContentProgress row,
        int[] state,
        bool purchase,
        RewardBag board)
    {
        if (state[TeleportIndex] != 0)
        {
            return ((int)PacketError.UserEventRouletteIsTeleportTurn, 0);
        }

        string prefix;
        if (purchase)
        {
            var purchaseMax = definition.Int("PurchaseMax");
            if (purchaseMax > 0 && row.Value2 >= purchaseMax)
            {
                return ((int)PacketError.UserEventRouletteIsMaxPurchase, 0);
            }

            if (!await rewards.SpendAsync(
                characterId,
                definition.Long("PurchaseMoneyId"),
                definition.Long("PurchasePrice"),
                board))
            {
                return ((int)PacketError.UserEventNotEnoughCost, 0);
            }

            row.Value2++;
            prefix = "Purchase";
        }
        else
        {
            if (state[FreeUsedIndex] >= FreeTurns(definition))
            {
                return ((int)PacketError.UserEventRouletteNotEnoughCount, 0);
            }

            state[FreeUsedIndex]++;
            prefix = "Free";
        }

        var rollMin = definition.Int($"{prefix}RouletteMin");
        var rollMax = Math.Max(rollMin, definition.Int($"{prefix}RouletteMax"));
        var roll = Random.Shared.Next(rollMin, rollMax + 1);

        if (Random.Shared.Next(100) < definition.Int($"{prefix}TeleportRate"))
        {
            state[TeleportIndex] = 1;
        }

        return (0, (int)row.Value + Math.Max(1, roll));
    }

    private async Task GrantGoalAsync(long characterId, CsvRow definition, int lap, RewardBag goal)
    {
        var goalLimit = definition.Int("GoalLimitCount");
        if (goalLimit != 0 && lap > goalLimit)
        {
            return;
        }

        var goalRewards = RewardRows(definition)
            .Where(reward => reward.Int("RewardCategory") == GoalRewardCategory && reward.Int("BoardCount") == lap);

        foreach (var reward in goalRewards)
        {
            await rewards.GrantAsync(characterId, reward.Long("RewardId"), reward.Long("RewardCount"), goal, reward.Int("RewardType"));
        }
    }

    /// <summary>The landing cell's reward for the current lap (else the nearest earlier lap, else any).</summary>
    private async Task GrantBoardAsync(long characterId, CsvRow definition, int lap, int index, RewardBag bag)
    {
        var cells = RewardRows(definition)
            .Where(reward => reward.Int("RewardCategory") == BoardRewardCategory && reward.Int("BoardIndex") == index)
            .ToList();

        var cell = cells.FirstOrDefault(reward => reward.Int("BoardCount") == lap + 1)
            ?? cells.LastOrDefault(reward => reward.Int("BoardCount") <= lap + 1)
            ?? cells.FirstOrDefault();

        if (cell is not null)
        {
            await rewards.GrantAsync(characterId, cell.Long("RewardId"), cell.Long("RewardCount"), bag, cell.Int("RewardType"));
        }
    }

    private IEnumerable<CsvRow> RewardRows(CsvRow definition)
    {
        return data.Table("USER_EVENT_ROULETTE_REWARD").Where("RewardGroupId", definition.Long("RewardGroupId"));
    }
}
