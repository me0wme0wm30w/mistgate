using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Content;
using Mistgate.Game.Characters;
using Mistgate.Game.Rewards;
using Mistgate.Game.UserEvents;
using Mistgate.GameData;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.GuildWars.Siege;

/// <summary>Siege-eve cheering user event: pick a side, spend materials, server-wide cheer totals.</summary>
public sealed class SiegeEveCheerService(
    GameTables data,
    RewardService rewards,
    ContentProgressService progress,
    GameDbContext db,
    UserEventService events)
{
    private const int DefenseTeam = 1;
    private const int SiegeTeam = 2;

    public async Task<(int Defense, int Siege)> CheerTotalsAsync(long userEventId)
    {
        var cheers = await db.Set<ContentProgress>()
            .AsNoTracking()
            .Where(cheer => cheer.Kind == ContentKinds.SiegeEve && cheer.Key == userEventId)
            .ToListAsync();

        var defense = cheers.Where(cheer => cheer.Value2 == DefenseTeam).Sum(cheer => cheer.Value);
        var siege = cheers.Where(cheer => cheer.Value2 == SiegeTeam).Sum(cheer => cheer.Value);

        return ((int)defense, (int)siege);
    }

    public async Task<(int Result, RewardBag Bag, int Count)> CheerAsync(long characterId, long userEventId, int team, int count)
    {
        var bag = new RewardBag();

        var userEvent = events.Event(userEventId);
        if (userEvent is null || team is < DefenseTeam or > SiegeTeam)
        {
            return ((int)PacketError.UserEventNotFoundTableData, bag, 0);
        }

        count = Math.Max(1, count);

        var cheer = await progress.GetAsync(characterId, ContentKinds.SiegeEve, userEventId);
        if (cheer.Value2 != 0 && cheer.Value2 != team)
        {
            return ((int)PacketError.UserEventAlreadyParticipate, bag, (int)cheer.Value);
        }

        var limit = userEvent.Int("RewardLimit");
        if (limit > 0 && cheer.Value + count > limit)
        {
            return ((int)PacketError.UserEventExceededMaxNumberOfRewards, bag, (int)cheer.Value);
        }

        var materialCount = Math.Max(1, userEvent.Long("MaterialItemCnt")) * count;
        if (!await rewards.SpendAsync(characterId, userEvent.Long("MaterialItemUseId"), materialCount, bag))
        {
            return ((int)PacketError.UserEventNotEnoughMeterial, bag, (int)cheer.Value);
        }

        var reward = data.Table("USER_EVENT_SIEGEEVE")
            .Where("UserEventId", userEventId)
            .FirstOrDefault(row => row.Int("RewardOwnerShip") == team);

        if (reward is not null)
        {
            var rewardCount = Math.Max(1, reward.Long("Reward_Item_Value")) * count;
            await rewards.GrantAsync(characterId, reward.Long("Reward_Item"), rewardCount, bag);
        }

        cheer.Value += count;
        cheer.Value2 = team;
        cheer.Time = UnixTime.Now;
        ContentProgressService.Touch(cheer);
        await rewards.SaveAsync();

        return (0, bag, (int)cheer.Value);
    }
}
