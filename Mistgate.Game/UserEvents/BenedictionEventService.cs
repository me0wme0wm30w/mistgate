using Mistgate.Domain.Content;
using Mistgate.Game.Characters;
using Mistgate.Game.Rewards;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.UserEvents;

/// <summary>Benediction user event (USEREVENT_BENEDICTION): incense offerings, each one usable once per event.</summary>
public sealed class BenedictionEventService(
    GameTables data,
    RewardService rewards,
    ContentProgressService progress,
    UserEventService events)
{
    private const string BenedictionTable = "USEREVENT_BENEDICTION";

    public List<CsvRow> Benedictions(long userEventTid)
    {
        var allRows = data.Table(BenedictionTable).Rows;
        var contentsId = events.Event(userEventTid)?.Int("EventContentsId") ?? 0;

        var eventRows = allRows
            .Where(row => row.Int("Event_Type") == userEventTid || (contentsId > 0 && row.Int("Event_Type") == contentsId))
            .ToList();

        if (eventRows.Count > 0)
        {
            return eventRows;
        }

        // No rows for this event: fall back to the first event type in the table.
        var fallbackType = allRows.FirstOrDefault()?.Int("Event_Type");

        return allRows.Where(row => row.Int("Event_Type") == fallbackType).ToList();
    }

    public async Task<List<benediction_data>> BenedictionListAsync(long characterId, long userEventTid)
    {
        var eventProgress = await progress.FindAsync(characterId, ContentKinds.Benediction, userEventTid);
        var usedBenedictions = ContentProgressService.Ints(eventProgress?.Data ?? "");

        return Benedictions(userEventTid)
            .Select(row => new benediction_data
            {
                Used = usedBenedictions.Contains(row.Int("Id")),
                IncenseType = row.Int("Incense_Type"),
                BenedictionTid = row.Int("Id"),
            })
            .ToList();
    }

    public async Task<(int Result, RewardBag Bag, benediction_data? Data)> BenedictionSelectAsync(
        long characterId,
        long userEventTid,
        int benedictionTid)
    {
        var bag = new RewardBag();

        var row = data.Table(BenedictionTable).Find("Id", benedictionTid);
        if (row is null)
        {
            return ((int)PacketError.UserEventNotFoundTableData, bag, null);
        }

        var eventProgress = await progress.GetAsync(characterId, ContentKinds.Benediction, userEventTid);
        var usedBenedictions = ContentProgressService.Ints(eventProgress.Data).ToList();

        if (usedBenedictions.Contains(benedictionTid))
        {
            return ((int)PacketError.UserEventCannotGainBenedictionItem, bag, null);
        }

        var incenseItemId = row.Long("UseItem_ID");
        var incenseCount = Math.Max(1, row.Long("Item_Value"));

        if (!await rewards.SpendAsync(characterId, incenseItemId, incenseCount, bag))
        {
            return ((int)PacketError.UserEventBenedictionSmallItem, bag, null);
        }

        var rewardItemId = row.Long("Reward_Item");
        var rewardCount = Math.Max(1, row.Long("Reward_Item_Value"));
        await rewards.GrantAsync(characterId, rewardItemId, rewardCount, bag);

        usedBenedictions.Add(benedictionTid);
        eventProgress.Data = ContentProgressService.Join(usedBenedictions);
        ContentProgressService.Touch(eventProgress);

        await rewards.SaveAsync();

        var benediction = new benediction_data
        {
            Used = true,
            IncenseType = row.Int("Incense_Type"),
            BenedictionTid = benedictionTid,
        };

        return (0, bag, benediction);
    }
}
