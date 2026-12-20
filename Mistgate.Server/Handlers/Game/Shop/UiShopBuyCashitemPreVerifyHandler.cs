using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Shop;

/// <summary>
/// CLIENT_GAME_UI_SHOP_BUY_CASHITEM_PRE_VERIFY -> GAME_CLIENT_UI_SHOP_BUY_CASHITEM_PRE_VERIFY: the platform-store
/// receipt
/// pre-check (the official server asks Google/Apple). Cash goods are free here, so every purchase passes; the order id
/// is the
/// client's transaction id (or a fresh one).
/// </summary>
[NoServerEffect("platform-store receipt check; no store behind this server, cash goods are free")]
[Packet(PacketType.ClientGameUiShopBuyCashitemPreVerify)]
public sealed class UiShopBuyCashitemPreVerifyHandler : PacketHandler<CLIENT_GAME_UI_SHOP_BUY_CASHITEM_PRE_VERIFY>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_UI_SHOP_BUY_CASHITEM_PRE_VERIFY req)
    {
        var orderId = string.IsNullOrEmpty(req.TransactionId)
            ? $"PS-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}"
            : req.TransactionId;

        var reply = new GAME_CLIENT_UI_SHOP_BUY_CASHITEM_PRE_VERIFY { Result = 0, OrderId = orderId };
        await ctx.SendAsync(PacketType.GameClientUiShopBuyCashitemPreVerify, reply);
    }
}
