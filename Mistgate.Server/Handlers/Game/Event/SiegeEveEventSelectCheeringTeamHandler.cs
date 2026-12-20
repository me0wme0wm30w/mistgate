using Mistgate.Game.GuildWars.Siege;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Event;

/// <summary>
/// CLIENT_GAME_SIEGE_EVE_EVENT_SELECT_CHEERING_TEAM {UserEventId, SelectCheeringTeam, CheeringCount} -> uses cheering
/// material, grants team reward -> GAME_CLIENT_SIEGE_EVE_EVENT_SELECT_CHEERING_TEAM.
/// </summary>
[Packet(PacketType.ClientGameSiegeEveEventSelectCheeringTeam)]
public sealed class SiegeEveEventSelectCheeringTeamHandler(SiegeEveCheerService cheers)
    : PacketHandler<CLIENT_GAME_SIEGE_EVE_EVENT_SELECT_CHEERING_TEAM>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_SIEGE_EVE_EVENT_SELECT_CHEERING_TEAM req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var (result, bag, count) =
            await cheers.CheerAsync(characterId, req.UserEventId, req.SelectCheeringTeam, req.CheeringCount);
        var (defense, siege) = await cheers.CheerTotalsAsync(req.UserEventId);

        var reply = new GAME_CLIENT_SIEGE_EVE_EVENT_SELECT_CHEERING_TEAM
        {
            Result = result,
            UserEventId = req.UserEventId,
            CheeringCount = count,
            TotalDefenseCheeringCount = defense,
            TotalSiegeCheeringCount = siege,
        };
        reply.DeleteItem.AddRange(bag.StackViews);
        reply.RewardItemInfo.AddRange(bag.Granted);
        reply.ChangeItemInfo.AddRange(bag.ItemViews);

        await ctx.SendAsync(PacketType.GameClientSiegeEveEventSelectCheeringTeam, reply);
    }
}
