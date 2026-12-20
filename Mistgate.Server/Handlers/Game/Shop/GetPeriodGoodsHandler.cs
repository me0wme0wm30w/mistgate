using Mistgate.Game.Shops;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Shop;

/// <summary>
/// CLIENT_GAME_GET_PERIOD_GOODS {GoodsId} -> daily reward of a bought period product (UI_SHOP_PERIOD) ->
/// GAME_CLIENT_GET_PERIOD_GOODS.
/// </summary>
[Packet(PacketType.ClientGameGetPeriodGoods)]
public sealed class GetPeriodGoodsHandler(PeriodGoodsService periods) : PacketHandler<CLIENT_GAME_GET_PERIOD_GOODS>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GET_PERIOD_GOODS req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        var (result, bag, view) = await periods.ClaimPeriodAsync(characterId, req.GoodsId);

        var reply = new GAME_CLIENT_GET_PERIOD_GOODS
        {
            Result = (uint)result,
            GoodsId = req.GoodsId,
            PeriodGoodsInfo = view,
            IsReset = false,
        };
        reply.CostInfo.AddRange(bag.CostInfos);
        reply.UpdateItems.AddRange(bag.ItemViews);

        await ctx.SendAsync(PacketType.GameClientGetPeriodGoods, reply);
    }
}
