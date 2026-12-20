using Mistgate.Game.Passes;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.EventPass;

/// <summary>
/// CLIENT_GAME_CHARACTER_EVENT_PASS_BUY_TICKET_MONEY {EventPassInfoUid, PurchaseNumber} -> activates the paid event
/// pass (free here) -> GAME_CLIENT_CHARACTER_EVENT_PASS_BUY_TICKET_MONEY.
/// </summary>
[Packet(PacketType.ClientGameCharacterEventPassBuyTicketMoney)]
public sealed class CharacterEventPassBuyTicketMoneyHandler(PassService passes)
    : PacketHandler<CLIENT_GAME_CHARACTER_EVENT_PASS_BUY_TICKET_MONEY>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHARACTER_EVENT_PASS_BUY_TICKET_MONEY req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var (result, bag) = await passes.BuyAsync(
            characterId,
            PassService.Event,
            req.EventPassInfoUid,
            (int)req.PurchaseNumber,
            useTicket: false);

        var reply = new GAME_CLIENT_CHARACTER_EVENT_PASS_BUY_TICKET_MONEY { ErrorId = (uint)result };
        reply.CostInfoList.AddRange(bag.CostInfos);
        reply.CharacterEventPassDateList.AddRange(await passes.EventDatesAsync(characterId));

        await ctx.SendAsync(PacketType.GameClientCharacterEventPassBuyTicketMoney, reply);
    }
}
