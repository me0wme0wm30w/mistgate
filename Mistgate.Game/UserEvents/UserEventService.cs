using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Content;
using Mistgate.Game.Characters;
using Mistgate.Game.Rewards;
using Mistgate.Game.Shops;
using Mistgate.GameData;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.UserEvents;

/// <summary>
/// User events (USER_EVENT + USER_EVENT_GOAL step rewards): open events, step availability and step claims. The mini-games
/// built on them live in their own services (Bingo/Roulette/Benediction/Painting EventService, SiegeEveCheerService,
/// EventSurveyService, MissionPassService). State persists as ContentProgress rows.
/// Step availability: attendance events (type 1xx) unlock one step per day, level/combat events (202/203, 201) compare
/// GoalCompleteValue with the character, other events (whose counters the server does not track) are fully open.
/// </summary>
public sealed class UserEventService(GameTables data, RewardService rewards, ContentProgressService progress, GameDbContext db)
{
    private const int CombatPointEventType = 201;
    private const int RewardSlotCount = 3;

    public static long Time(string text) => ShopService.ParseTime(text);

    public CsvRow? Event(long eventId) => data.Table("USER_EVENT").Find("EventId", eventId);

    public static bool IsOpen(CsvRow userEvent)
    {
        var start = Time(userEvent["StartTime"]);
        var end = Time(userEvent["CloseTime"]);
        var now = UnixTime.Now;

        var started = start == 0 || start <= now;
        var notClosed = end == 0 || now < end;

        return started && notClosed;
    }

    public IEnumerable<CsvRow> OpenEvents => data.Table("USER_EVENT").Rows.Where(IsOpen);

    public List<CsvRow> Goals(long eventId) =>
        data.Table("USER_EVENT_GOAL")
            .Where("EventId", eventId)
            .OrderBy(goal => goal.Int("GoalCompleteStep"))
            .ToList();

    private static bool IsAttendance(int eventType) => eventType is >= 100 and < 200;

    private static bool IsLevelOrCombat(int eventType) => eventType is CombatPointEventType or 202 or 203;

    // ---------------------------------------------------------------- step events

    /// <summary>Event progress row, with today's attendance counted for attendance events.</summary>
    public async Task<ContentProgress> StateAsync(long characterId, CsvRow userEvent)
    {
        var state = await progress.GetAsync(characterId, ContentKinds.UserEvent, userEvent.Int("EventId"));

        if (IsAttendance(userEvent.Int("EventType")) && !ContentProgressService.SameDay(state.Time, UnixTime.Now))
        {
            var maxStep = userEvent.Int("MaxStep");
            if (maxStep <= 0 || state.Value < maxStep)
            {
                state.Value++;
            }

            state.Time = UnixTime.Now;
            ContentProgressService.Touch(state);
        }

        return state;
    }

    /// <summary>Highest step the character may claim now.</summary>
    public async Task<int> AvailableStepAsync(long characterId, CsvRow userEvent, ContentProgress state)
    {
        var eventType = userEvent.Int("EventType");
        var goals = Goals(userEvent.Int("EventId"));

        if (IsAttendance(eventType))
        {
            return (int)state.Value;
        }

        if (IsLevelOrCombat(eventType))
        {
            var character = await db.Characters.AsNoTracking()
                .Where(row => row.Id == characterId)
                .Select(row => new { row.Level, row.CombatPoint })
                .FirstOrDefaultAsync();

            long reached = eventType == CombatPointEventType
                ? character?.CombatPoint ?? 0
                : character?.Level ?? 0;

            return goals
                .Where(goal => goal.Long("GoalCompleteValue") <= reached)
                .Select(goal => goal.Int("GoalCompleteStep"))
                .DefaultIfEmpty(0)
                .Max();
        }

        return goals
            .Select(goal => goal.Int("GoalCompleteStep"))
            .DefaultIfEmpty(userEvent.Int("MaxStep"))
            .Max();
    }

    public static List<int> Rewarded(ContentProgress state) => ContentProgressService.Ints(state.Data).ToList();

    public async Task<_user_event_info> ViewAsync(long characterId, CsvRow userEvent)
    {
        var state = await StateAsync(characterId, userEvent);
        var available = await AvailableStepAsync(characterId, userEvent, state);
        var rewarded = Rewarded(state);

        var goalSteps = Goals(userEvent.Int("EventId")).Select(goal => goal.Int("GoalCompleteStep")).ToHashSet();
        var hasUnclaimed = Enumerable.Range(1, Math.Max(0, available))
            .Any(step => !rewarded.Contains(step) && goalSteps.Contains(step));

        var view = new _user_event_info
        {
            EventId = userEvent.Int("EventId"),
            EventStep = available,
            RewardAvailable = hasUnclaimed ? 1 : 0,
            EventEndTime = Time(userEvent["CloseTime"]),
            CumulativeStep = (int)state.Value,
        };
        view.RewardedStep.AddRange(rewarded.OrderBy(step => step));

        var bonusCycle = userEvent.Int("AttendanceBonusCycle");
        if (bonusCycle > 0)
        {
            view.AvailableBonusStep = (int)state.Value / bonusCycle;
            view.BonusRewardAvailable = view.AvailableBonusStep > (int)state.Value2 ? 1 : 0;
        }

        return view;
    }

    public async Task<List<_user_event_info>> AllAsync(long characterId)
    {
        var views = new List<_user_event_info>();
        foreach (var userEvent in OpenEvents)
        {
            views.Add(await ViewAsync(characterId, userEvent));
        }

        await progress.SaveAsync();

        return views;
    }

    private async Task GrantGoalAsync(long characterId, CsvRow goal, RewardBag bag, bool bonus)
    {
        for (var slot = 1; slot <= RewardSlotCount; slot++)
        {
            await rewards.GrantAsync(
                characterId,
                goal.Long($"Reward{slot}Id"),
                goal.Long($"Reward{slot}Count"),
                bag,
                goal.Int($"Reward{slot}Type"));
        }

        if (bonus)
        {
            await rewards.GrantAsync(
                characterId,
                goal.Long("BonusRewardId"),
                goal.Long("BonusRewardCount"),
                bag,
                goal.Int("BonusRewardType"));
        }
    }

    /// <summary>Claim the reward of <paramref name="step"/> (0 = next unclaimed). <paramref name="retry"/> = missed step, pays RetryGoalCost.</summary>
    public async Task<(int Result, RewardBag Bag, _user_event_info? Info)> ProgressAsync(
        long characterId,
        long eventId,
        int step,
        bool retry)
    {
        var bag = new RewardBag();

        var userEvent = Event(eventId);
        if (userEvent is null)
        {
            return ((int)PacketError.UserEventNotFoundTableData, bag, null);
        }

        if (!IsOpen(userEvent))
        {
            return ((int)PacketError.UserEventNotProgressEvent, bag, null);
        }

        var minLevel = userEvent.Int("EventMinLevel");
        if (minLevel > 0 && await rewards.LevelAsync(characterId) < minLevel)
        {
            return ((int)PacketError.UserEventNotReqLevel, bag, null);
        }

        var state = await StateAsync(characterId, userEvent);
        var rewarded = Rewarded(state);
        var goals = Goals(eventId);
        var available = await AvailableStepAsync(characterId, userEvent, state);

        if (step <= 0)
        {
            step = goals
                .Select(goal => goal.Int("GoalCompleteStep"))
                .Where(goalStep => !rewarded.Contains(goalStep))
                .DefaultIfEmpty(0)
                .Min();
        }

        var claimedGoal = goals.FirstOrDefault(goal => goal.Int("GoalCompleteStep") == step);
        var error = await CheckClaimAsync(characterId, claimedGoal, step, rewarded, available, retry, bag);
        if (error != PacketError.None)
        {
            return ((int)error, bag, null);
        }

        var bonusCycle = userEvent.Int("AttendanceBonusCycle");
        var bonus = bonusCycle > 0 && step % bonusCycle == 0;
        await GrantGoalAsync(characterId, claimedGoal!, bag, bonus);

        if (bonus)
        {
            state.Value2++;
        }

        rewarded.Add(step);
        state.Data = ContentProgressService.Join(rewarded);
        ContentProgressService.Touch(state);
        await rewards.SaveAsync();

        return (0, bag, await ViewAsync(characterId, userEvent));
    }

    /// <summary>Whether <paramref name="step"/> may be claimed; a missed step is bought back with RetryGoalCost when retrying.</summary>
    private async Task<PacketError> CheckClaimAsync(
        long characterId,
        CsvRow? goal,
        int step,
        List<int> rewarded,
        int available,
        bool retry,
        RewardBag bag)
    {
        if (goal is null)
        {
            return PacketError.UserEventInvalidEventStep;
        }

        if (rewarded.Contains(step))
        {
            return PacketError.UserEventAlreadyParticipate;
        }

        if (step <= available)
        {
            return PacketError.None;
        }

        if (!retry)
        {
            return PacketError.UserEventConditionIsNotMet;
        }

        var paid = await rewards.SpendAsync(characterId, goal.Long("RetryGoalCostId"), goal.Long("RetryGoalCostValue"), bag);

        return paid ? PacketError.None : PacketError.UserEventNotEnoughCost;
    }

    // ---------------------------------------------------------------- misc

    /// <summary>Daily first access flag: 1 the first time it is asked on a new day.</summary>
    public async Task<int> DailyFirstAccessAsync(long characterId)
    {
        var state = await progress.GetAsync(characterId, ContentKinds.UserEvent, 0);
        var firstToday = !ContentProgressService.SameDay(state.Time, UnixTime.Now);

        state.Time = UnixTime.Now;
        ContentProgressService.Touch(state);
        await progress.SaveAsync();

        return firstToday ? 1 : 0;
    }

    public Task<long> BalanceAsync(long characterId, long id) => rewards.BalanceAsync(characterId, id);
}
