using Mistgate.Game.Shops;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Gacha;

/// <summary>
/// CLIENT_GAME_GACHA_PULL {GachaType, IsManyCount, MoneyType} -> pays ticket/money, rolls GACHA_GROUP/GACHA_LIST
/// -> GAME_CLIENT_GACHA_PULL.
/// </summary>
[Packet(PacketType.ClientGameGachaPull)]
public sealed class GachaPullHandler(GachaService gacha) : PacketHandler<CLIENT_GAME_GACHA_PULL>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GACHA_PULL req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var (result, bag, info) = await gacha.PullAsync(characterId, req.GachaType, req.IsManyCount, req.MoneyType);

        var reply = new GAME_CLIENT_GACHA_PULL
        {
            Result = result,
            GachaInfo = info,
            GachaPullType = req.GachaPullType,
            UseItemInfo = bag.FirstStack,
        };
        reply.CostInfos.AddRange(bag.CostInfos);
        reply.UpdateItems.AddRange(bag.ItemViews);
        if (result == 0)
        {
            reply.GachaItems.AddRange(bag.Granted);
        }

        await ctx.SendAsync(PacketType.GameClientGachaPull, reply);
    }
}
