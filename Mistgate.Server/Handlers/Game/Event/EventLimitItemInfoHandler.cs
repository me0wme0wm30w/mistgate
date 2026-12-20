using Mistgate.Game;
using Mistgate.Game.Characters;
using Mistgate.Game.UserEvents;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Event;

/// <summary>
/// CLIENT_GAME_EVENT_LIMIT_ITEM_INFO {EventId} -> GAME_CLIENT_EVENT_LIMIT_ITEM_INFO: EVENT_DROP limited items
/// (owned/limit) and event end time.
/// </summary>
[Packet(PacketType.ClientGameEventLimitItemInfo)]
public sealed class EventLimitItemInfoHandler(UserEventService events, GameTables data)
    : PacketHandler<CLIENT_GAME_EVENT_LIMIT_ITEM_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_EVENT_LIMIT_ITEM_INFO req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var userEvent = events.Event(req.EventId);
        var reply = new GAME_CLIENT_EVENT_LIMIT_ITEM_INFO
        {
            EventId = req.EventId,
            ExtendedDataId = userEvent?.Int("EventContentsId") ?? 0,
        };

        var wantedItems = WantedItems(userEvent);
        var drops = data.Table("EVENT_DROP").Rows
            .Where(drop => drop.Long("DropItemId") > 0)
            .GroupBy(drop => drop.Long("DropItemId"))
            .Select(group => group.First())
            .Where(drop => wantedItems.Count == 0 || wantedItems.Contains(drop.Long("DropItemId")));

        foreach (var drop in drops)
        {
            var itemId = drop.Long("DropItemId");
            reply.EventLimitItem.Add(new _limit_item_data
            {
                ItemIndex = (int)itemId,
                ItemCount = (int)await events.BalanceAsync(characterId, itemId),
                ItemMaxLimit = drop.Int("LimitCountValue"),
            });
        }

        if (userEvent is not null)
        {
            reply.ContentsEndTime.Add(new _event_content_end_time
            {
                EventContentType = userEvent.Int("EventType"),
                ContentEndTime = UserEventService.Time(userEvent["CloseTime"]),
                LimitResetTime = ContentProgressService.NextDay(UnixTime.Now),
            });
        }

        await ctx.SendAsync(PacketType.GameClientEventLimitItemInfo, reply);
    }

    private static HashSet<long> WantedItems(CsvRow? userEvent)
    {
        if (userEvent is null)
        {
            return [];
        }

        return new[] { userEvent.Long("EventItemId"), userEvent.Long("MaterialItemUseId") }
            .Where(itemId => itemId > 0)
            .ToHashSet();
    }
}
