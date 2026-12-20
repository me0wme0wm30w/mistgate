using Mistgate.Domain.Content;
using Mistgate.Game.Shops;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Shop;

/// <summary>
/// CLIENT_GAME_RECEIVE_GIFT_CASHBAG_HISTORY_LIST -> GAME_CLIENT_RECEIVE_GIFT_CASHBAG_HISTORY_LIST (gifts this character
/// received).
/// </summary>
[Packet(PacketType.ClientGameReceiveGiftCashbagHistoryList)]
public sealed class ReceiveGiftCashbagHistoryListHandler(CashbagService cashbag)
    : PacketHandler<CLIENT_GAME_RECEIVE_GIFT_CASHBAG_HISTORY_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_RECEIVE_GIFT_CASHBAG_HISTORY_LIST req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        var reply = new GAME_CLIENT_RECEIVE_GIFT_CASHBAG_HISTORY_LIST { Result = 0 };
        reply.GiftCashbagHistoryList.AddRange(await cashbag.GiftHistoryAsync(characterId, ContentKinds.GiftReceived));

        await ctx.SendAsync(PacketType.GameClientReceiveGiftCashbagHistoryList, reply);
    }
}
