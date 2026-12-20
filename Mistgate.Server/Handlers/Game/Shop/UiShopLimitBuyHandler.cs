using Mistgate.Game.Shops;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Shop;

/// <summary>
/// CLIENT_GAME_UI_SHOP_LIMIT_BUY -> GAME_CLIENT_UI_SHOP_LIMIT_BUY: per-goods purchase counts (reset by period).
/// </summary>
[Packet(PacketType.ClientGameUiShopLimitBuy)]
public sealed class UiShopLimitBuyHandler(UiShopService uiShop) : PacketHandler<CLIENT_GAME_UI_SHOP_LIMIT_BUY>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_UI_SHOP_LIMIT_BUY req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        var reply = new GAME_CLIENT_UI_SHOP_LIMIT_BUY();
        reply.LimitDataList.AddRange(await uiShop.UiLimitsAsync(characterId));

        await ctx.SendAsync(PacketType.GameClientUiShopLimitBuy, reply);
    }
}
