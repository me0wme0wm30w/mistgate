using Mistgate.Game.Shops;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Shop;

/// <summary>
/// CLIENT_GAME_NPC_SHOP_DATA_REFRESH {NpcId, ShopId} -> pays the refresh cost, re-rolls random goods ->
/// GAME_CLIENT_NPC_SHOP_DATA_REFRESH.
/// </summary>
[Packet(PacketType.ClientGameNpcShopDataRefresh)]
public sealed class NpcShopDataRefreshHandler(ShopService shop) : PacketHandler<CLIENT_GAME_NPC_SHOP_DATA_REFRESH>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_NPC_SHOP_DATA_REFRESH req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        var (result, bag) = await shop.RefreshNpcShopAsync(characterId, req.ShopId);

        var reply = new GAME_CLIENT_NPC_SHOP_DATA_REFRESH();
        reply.MoneyInfo.AddRange(bag.CostInfos);

        if (await shop.NpcShopAsync(characterId, req.ShopId) is { } npcShop)
        {
            reply.ShopInfo = npcShop.Info;
            reply.ShopItemList.AddRange(npcShop.Items);
        }
        else
        {
            reply.ShopInfo = new _shop_npc_data { ShopId = req.ShopId };
        }

        if (result != 0)
        {
            ctx.Log.LogDebug("npc shop refresh {Shop} failed: {Result}", req.ShopId, result);
        }

        await ctx.SendAsync(PacketType.GameClientNpcShopDataRefresh, reply);
    }
}
