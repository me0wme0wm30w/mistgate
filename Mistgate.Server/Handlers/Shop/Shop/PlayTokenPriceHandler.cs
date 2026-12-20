using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Shop.Shop;

/// <summary>
/// CLIENT_SHOP_PLAY_TOKEN_PRICE -> SHOP_CLIENT_PLAY_TOKEN_PRICE: PLAY token / WEMIX pay exchange rates from the token
/// market.
/// No market here: fixed 1.0.
/// </summary>
[NoServerEffect("token market price feed; no market behind this server")]
[Packet(PacketType.ClientShopPlayTokenPrice)]
public sealed class PlayTokenPriceHandler : PacketHandler<CLIENT_SHOP_PLAY_TOKEN_PRICE>
{
    private const double FixedPrice = 1.0;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_SHOP_PLAY_TOKEN_PRICE req)
    {
        var reply = new SHOP_CLIENT_PLAY_TOKEN_PRICE { PlayTokenPrice = FixedPrice, WemixPayPrice = FixedPrice };

        await ctx.SendAsync(PacketType.ShopClientPlayTokenPrice, reply);
    }
}
