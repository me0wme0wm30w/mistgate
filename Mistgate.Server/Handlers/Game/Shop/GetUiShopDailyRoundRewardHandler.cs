using Mistgate.Game.Shops;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Shop;

/// <summary>
/// CLIENT_GAME_GET_UI_SHOP_DAILY_ROUND_REWARD {TabId} -> next unlocked step reward ->
/// GAME_CLIENT_GET_UI_SHOP_DAILY_ROUND_REWARD.
/// </summary>
[Packet(PacketType.ClientGameGetUiShopDailyRoundReward)]
public sealed class GetUiShopDailyRoundRewardHandler(DailyRoundShopService rounds)
    : PacketHandler<CLIENT_GAME_GET_UI_SHOP_DAILY_ROUND_REWARD>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GET_UI_SHOP_DAILY_ROUND_REWARD req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        var (result, bag, info) = await rounds.ClaimRoundAsync(characterId, req.TabId);

        var reply = new GAME_CLIENT_GET_UI_SHOP_DAILY_ROUND_REWARD
        {
            Result = (uint)result,
            TabId = req.TabId,
            AvailableStep = info?.AvailableStep ?? 0,
            CurrentStep = info?.CurrentStep ?? 0,
        };
        reply.CostInfo.AddRange(bag.CostInfos);
        reply.UpdateItems.AddRange(bag.ItemViews);

        await ctx.SendAsync(PacketType.GameClientGetUiShopDailyRoundReward, reply);
    }
}
