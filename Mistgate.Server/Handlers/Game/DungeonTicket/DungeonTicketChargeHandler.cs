using Mistgate.Game.Instances;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.DungeonTicket;

/// <summary>
/// CLIENT_GAME_DUNGEON_TICKET_CHARGE {DungeonTicketType, ItemCheck} -> +1 ticket by ticket item or
/// DUNGEON_TICKET_CHARGE price -> GAME_CLIENT_DUNGEON_TICKET_CHARGE.
/// </summary>
[Packet(PacketType.ClientGameDungeonTicketCharge)]
public sealed class DungeonTicketChargeHandler(DungeonService dungeons)
    : PacketHandler<CLIENT_GAME_DUNGEON_TICKET_CHARGE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_DUNGEON_TICKET_CHARGE req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var (result, bag, info) = await dungeons.ChargeAsync(characterId, req.DungeonTicketType, req.ItemCheck);

        var reply = new GAME_CLIENT_DUNGEON_TICKET_CHARGE
        {
            Result = result,
            DungeonTicketType = req.DungeonTicketType,
            DungeonTicketInfo = info,
        };
        reply.CostInfos.AddRange(bag.CostInfos);
        reply.DelItemList.AddRange(bag.StackViews);

        await ctx.SendAsync(PacketType.GameClientDungeonTicketCharge, reply);
    }
}
