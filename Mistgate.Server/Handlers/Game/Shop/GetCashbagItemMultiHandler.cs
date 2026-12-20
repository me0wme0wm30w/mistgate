using Mistgate.Game.Shops;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Shop;

/// <summary>
/// CLIENT_GAME_GET_CASHBAG_ITEM_MULTI {IsGift} -> deliver every pending cash-bag entry (gifts only when IsGift) ->
/// GAME_CLIENT_GET_CASHBAG_ITEM_MULTI.
/// </summary>
[Packet(PacketType.ClientGameGetCashbagItemMulti)]
public sealed class GetCashbagItemMultiHandler(CashbagService cashbag)
    : PacketHandler<CLIENT_GAME_GET_CASHBAG_ITEM_MULTI>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GET_CASHBAG_ITEM_MULTI req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        var pending = await cashbag.CashbagAsync(characterId);
        var entries = pending
            .Where(entry => req.IsGift ? entry.Data != "" : entry.Data == "")
            .ToList();

        var reply = new GAME_CLIENT_GET_CASHBAG_ITEM_MULTI { Result = 0, IsEnd = true };
        var latestCosts = new Dictionary<int, _cost_info>();
        var updatedItems = new List<_character_inven_item>();

        foreach (var entry in entries)
        {
            var (result, bag) = await cashbag.TakeCashbagAsync(characterId, entry.Key);
            if (result != 0)
            {
                reply.StopResult = (uint)result;
                break;
            }

            reply.IndexList.Add(new _cashbag_index { PayId = entry.Key });
            foreach (var cost in bag.CostInfos)
            {
                latestCosts[cost.CostSubType] = cost;
            }

            updatedItems.AddRange(bag.ItemViews);
        }

        var latestItems = updatedItems
            .GroupBy(item => item.ItemUid)
            .Select(group => group.Last());

        reply.CostInfo.AddRange(latestCosts.Values);
        reply.UpdateItems.AddRange(latestItems);

        await ctx.SendAsync(PacketType.GameClientGetCashbagItemMulti, reply);
    }
}
