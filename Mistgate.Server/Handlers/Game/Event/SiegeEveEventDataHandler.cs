using Mistgate.Domain.Content;
using Mistgate.Game.Characters;
using Mistgate.Game.GuildWars.Siege;
using Mistgate.Game.UserEvents;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Event;

/// <summary>
/// CLIENT_GAME_SIEGE_EVE_EVENT_DATA {UserEventId} -> GAME_CLIENT_SIEGE_EVE_EVENT_DATA: material count, server-wide
/// cheering totals, own cheering.
/// </summary>
[Packet(PacketType.ClientGameSiegeEveEventData)]
public sealed class SiegeEveEventDataHandler(
    UserEventService events,
    SiegeEveCheerService cheers,
    ContentProgressService progress) : PacketHandler<CLIENT_GAME_SIEGE_EVE_EVENT_DATA>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_SIEGE_EVE_EVENT_DATA req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var userEvent = events.Event(req.UserEventId);
        var ownCheering = await progress.FindAsync(characterId, ContentKinds.SiegeEve, req.UserEventId);
        var (defense, siege) = await cheers.CheerTotalsAsync(req.UserEventId);

        var materialCount = userEvent is null
            ? 0
            : (int)await events.BalanceAsync(characterId, userEvent.Long("MaterialItemUseId"));
        var isOpen = userEvent is not null && UserEventService.IsOpen(userEvent);

        await ctx.SendAsync(PacketType.GameClientSiegeEveEventData, new GAME_CLIENT_SIEGE_EVE_EVENT_DATA
        {
            Result = userEvent is null ? (int)PacketError.UserEventNotFoundTableData : 0,
            UserEventId = req.UserEventId,
            EventItemCount = materialCount,
            TotalDefenseCheeringCount = defense,
            TotalSiegeCheeringCount = siege,
            CheeringCount = (int)(ownCheering?.Value ?? 0),
            CheeringEventState = isOpen ? 1 : 0,
        });
    }
}
