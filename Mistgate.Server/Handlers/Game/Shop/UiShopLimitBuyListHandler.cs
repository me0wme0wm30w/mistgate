using Mistgate.Game.Shops;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Shop;

/// <summary>
/// CLIENT_GAME_UI_SHOP_LIMIT_BUY_LIST -> GAME_CLIENT_UI_SHOP_LIMIT_BUY_LIST (chunks of 200, last has IsEnd).
/// </summary>
[Packet(PacketType.ClientGameUiShopLimitBuyList)]
public sealed class UiShopLimitBuyListHandler(UiShopService uiShop) : PacketHandler<CLIENT_GAME_UI_SHOP_LIMIT_BUY_LIST>
{
    private const int ChunkSize = 200;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_UI_SHOP_LIMIT_BUY_LIST req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        var limits = await uiShop.UiLimitsAsync(characterId);

        // At least one (possibly empty) chunk is always sent so the client sees IsEnd.
        for (var offset = 0; offset < Math.Max(1, limits.Count); offset += ChunkSize)
        {
            var reply = new GAME_CLIENT_UI_SHOP_LIMIT_BUY_LIST { IsEnd = offset + ChunkSize >= limits.Count };
            reply.LimitDataList.AddRange(limits.Skip(offset).Take(ChunkSize));

            await ctx.SendAsync(PacketType.GameClientUiShopLimitBuyList, reply);
        }
    }
}
