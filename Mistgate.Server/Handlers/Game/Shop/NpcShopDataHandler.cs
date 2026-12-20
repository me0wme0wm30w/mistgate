using Mistgate.Game.Shops;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Shop;

/// <summary>
/// CLIENT_GAME_NPC_SHOP_DATA {NpcId, ShopId} -> GAME_CLIENT_NPC_SHOP_DATA: shop info + goods from
/// NPC_SHOP_LIST/NPC_SHOP_GOODS
/// (or SHOP_LIST/SHOP_GOODS).
/// </summary>
[Packet(PacketType.ClientGameNpcShopData)]
public sealed class NpcShopDataHandler(ShopService shop) : PacketHandler<CLIENT_GAME_NPC_SHOP_DATA>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_NPC_SHOP_DATA req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        var reply = new GAME_CLIENT_NPC_SHOP_DATA();

        if (await shop.NpcShopAsync(characterId, req.ShopId) is { } npcShop)
        {
            reply.ShopInfo = npcShop.Info;
            reply.ShopItemList.AddRange(npcShop.Items);
        }
        else
        {
            reply.ShopInfo = new _shop_npc_data { ShopId = req.ShopId };
        }

        await ctx.SendAsync(PacketType.GameClientNpcShopData, reply);
    }
}
