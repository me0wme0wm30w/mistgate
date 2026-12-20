using Mistgate.Game.Passes;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.BattlePass;

/// <summary>
/// CLIENT_GAME_CHARACTER_BATTLE_PASS_BUY_TICKET_ITEM {BattlePassInfoUid, PurchaseNumber} -> activates the paid pass
/// (ticket item used when owned) -> GAME_CLIENT_CHARACTER_BATTLE_PASS_BUY_TICKET_ITEM.
/// </summary>
[Packet(PacketType.ClientGameCharacterBattlePassBuyTicketItem)]
public sealed class CharacterBattlePassBuyTicketItemHandler(PassService passes)
    : PacketHandler<CLIENT_GAME_CHARACTER_BATTLE_PASS_BUY_TICKET_ITEM>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHARACTER_BATTLE_PASS_BUY_TICKET_ITEM req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var (result, bag) = await passes.BuyAsync(
            characterId,
            PassService.Battle,
            req.BattlePassInfoUid,
            (int)req.PurchaseNumber,
            useTicket: true);

        var reply = new GAME_CLIENT_CHARACTER_BATTLE_PASS_BUY_TICKET_ITEM { ErrorId = (uint)result };
        reply.DelItemList.AddRange(bag.StackViews);
        reply.CharacterBattlePassDateList.AddRange(await passes.BattleDatesAsync(characterId));

        await ctx.SendAsync(PacketType.GameClientCharacterBattlePassBuyTicketItem, reply);
    }
}
