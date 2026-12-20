using Mistgate.Game.Rewards;
using Mistgate.Game.Shops;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Shop;

/// <summary>
/// CLIENT_GAME_RECEIVE_CASHBAG_ITEM {GoodsId, InsertTime} (no reply) -> delivers the matching cash-bag entry, pushes
/// what it gave (items as an item update, balances as cost info) and the updated cash bag.
/// </summary>
[Packet(PacketType.ClientGameReceiveCashbagItem)]
public sealed class ReceiveCashbagItemHandler(CashbagService cashbag) : PacketHandler<CLIENT_GAME_RECEIVE_CASHBAG_ITEM>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_RECEIVE_CASHBAG_ITEM req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        var pending = await cashbag.CashbagAsync(characterId);

        // Prefer the entry inserted at the given time; fall back to any entry for the same goods.
        var entry = pending.FirstOrDefault(candidate => candidate.Value == req.GoodsId
                                                        && (req.InsertTime == 0 || candidate.Time == req.InsertTime))
                    ?? pending.FirstOrDefault(candidate => candidate.Value == req.GoodsId);

        if (entry is not null)
        {
            var (result, bag) = await cashbag.TakeCashbagAsync(characterId, entry.Key);
            if (result == 0)
            {
                await RewardPush.SendAsync(ctx, bag);
            }
        }

        await ctx.SendAsync(PacketType.GameClientCharacterCashbagData, await cashbag.CashbagDataAsync(characterId));
    }
}
