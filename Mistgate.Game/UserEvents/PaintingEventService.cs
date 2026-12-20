using Mistgate.Domain.Content;
using Mistgate.Game.Characters;
using Mistgate.Game.Rewards;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.UserEvents;

/// <summary>Painting user event (USER_EVENT_PAINTING): hand in a full set of collection pieces for the first / repeat reward.</summary>
public sealed class PaintingEventService(GameTables data, RewardService rewards, ContentProgressService progress, UserEventService events)
{
    public CsvRow? Painting(long userEventId)
    {
        var userEvent = events.Event(userEventId);
        var paintings = data.Table("USER_EVENT_PAINTING");
        var byEventContents = userEvent is null ? null : paintings.Find("PaintingId", userEvent.Int("EventContentsId"));

        return byEventContents
            ?? paintings.Find("PaintingId", userEventId)
            ?? paintings.Rows.FirstOrDefault();
    }

    /// <summary>Hand in one of each collection piece; first completion grants FirstReward, later ones RepeatReward.</summary>
    public async Task<(int Result, RewardBag Bag)> PaintingAsync(long characterId, long userEventId)
    {
        var bag = new RewardBag();
        var painting = Painting(userEventId);
        if (painting is null)
        {
            return ((int)PacketError.UserEventNotFoundTableData, bag);
        }

        var pieces = RewardService.Longs(painting, "PaintingCollectionItemId");
        var counts = RewardService.Longs(painting, "PaintingCollectionItemValue");

        for (var i = 0; i < pieces.Length; i++)
        {
            if (await rewards.BalanceAsync(characterId, pieces[i]) < PieceCount(counts, i))
            {
                return ((int)PacketError.UserEventNotEnoughMeterial, bag);
            }
        }

        for (var i = 0; i < pieces.Length; i++)
        {
            await rewards.SpendAsync(characterId, pieces[i], PieceCount(counts, i), bag);
        }

        var eventProgress = await progress.GetAsync(characterId, ContentKinds.Painting, userEventId);
        var isFirst = eventProgress.Value == 0;
        var rewardItemId = painting.Long(isFirst ? "FirstRewardItemId" : "RepeatRewardItemId");
        var rewardCount = Math.Max(1, painting.Long(isFirst ? "FirstRewardItemValue" : "RepeatRewardItemValue"));
        await rewards.GrantAsync(characterId, rewardItemId, rewardCount, bag);

        eventProgress.Value++;
        eventProgress.Time = UnixTime.Now;
        ContentProgressService.Touch(eventProgress);
        await rewards.SaveAsync();

        return (0, bag);
    }

    private static long PieceCount(long[] counts, int index) => Math.Max(1, counts.ElementAtOrDefault(index));
}
