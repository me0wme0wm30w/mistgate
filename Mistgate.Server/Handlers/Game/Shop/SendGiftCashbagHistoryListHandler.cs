using Mistgate.Domain.Content;
using Mistgate.Game.Shops;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Shop;

/// <summary>
/// CLIENT_GAME_SEND_GIFT_CASHBAG_HISTORY_LIST -> GAME_CLIENT_SEND_GIFT_CASHBAG_HISTORY_LIST (gifts this character
/// sent).
/// </summary>
[Packet(PacketType.ClientGameSendGiftCashbagHistoryList)]
public sealed class SendGiftCashbagHistoryListHandler(CashbagService cashbag)
    : PacketHandler<CLIENT_GAME_SEND_GIFT_CASHBAG_HISTORY_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_SEND_GIFT_CASHBAG_HISTORY_LIST req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        var reply = new GAME_CLIENT_SEND_GIFT_CASHBAG_HISTORY_LIST { Result = 0 };
        reply.GiftCashbagHistoryList.AddRange(await cashbag.GiftHistoryAsync(characterId, ContentKinds.GiftSent));

        await ctx.SendAsync(PacketType.GameClientSendGiftCashbagHistoryList, reply);
    }
}
