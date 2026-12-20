using Mistgate.Game.UserEvents;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Event;

/// <summary>
/// CLIENT_GAME_ESCORT_AGENCY_EVENT_INFO -> GAME_CLIENT_ESCORT_AGENCY_EVENT_INFO: USER_EVENT_AGENCY material
/// items owned.
/// </summary>
[Packet(PacketType.ClientGameEscortAgencyEventInfo)]
public sealed class EscortAgencyEventInfoHandler(UserEventService events, GameTables data)
    : PacketHandler<CLIENT_GAME_ESCORT_AGENCY_EVENT_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_ESCORT_AGENCY_EVENT_INFO req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var reply = new GAME_CLIENT_ESCORT_AGENCY_EVENT_INFO();
        foreach (var agency in data.Table("USER_EVENT_AGENCY").Rows)
        {
            var materialItemId = agency.Long("MaterialItemId");
            var limit = agency.Long("LimitCountValue") > 0 ? agency.Long("LimitCountValue") : long.MaxValue;
            var owned = await events.BalanceAsync(characterId, materialItemId);

            reply.EventLimitItem.Add(new _limit_item_info
            {
                ItemIndex = (int)materialItemId,
                ItemCount = (int)Math.Min(limit, owned),
            });
        }

        await ctx.SendAsync(PacketType.GameClientEscortAgencyEventInfo, reply);
    }
}
