using Mistgate.Game.Passes;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.BattlePassPremium;

/// <summary>
/// CLIENT_GAME_PREMIUM_BATTLEPASS_REWARD {BattlePassId, PremiumPassId, IsImmediateReward, RewardStep}
/// -> daily step reward -> GAME_CLIENT_PREMIUM_BATTLEPASS_REWARD.
/// </summary>
[Packet(PacketType.ClientGamePremiumBattlepassReward)]
public sealed class PremiumBattlepassRewardHandler(PassService passes)
    : PacketHandler<CLIENT_GAME_PREMIUM_BATTLEPASS_REWARD>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_PREMIUM_BATTLEPASS_REWARD req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var info = passes.Info(req.BattlePassId) ?? passes.PremiumInfos().FirstOrDefault(premium =>
            premium.Long("PremiumPassId1") == req.PremiumPassId || premium.Long("PremiumPassId2") == req.PremiumPassId);

        var reply = new GAME_CLIENT_PREMIUM_BATTLEPASS_REWARD();
        if (info is null)
        {
            reply.Result = (int)PacketError.BattlePassNotExistProductId;
        }
        else
        {
            var (result, bag) = await passes.PremiumRewardAsync(
                characterId,
                info,
                req.PremiumPassId,
                req.RewardStep,
                req.IsImmediateReward);

            reply.Result = result;
            reply.RewardItemInfo.AddRange(bag.ItemViews);
            reply.CostInfoList.AddRange(bag.CostInfos);
            reply.BattlePassInfo = await passes.PremiumViewAsync(characterId, info);
        }

        await ctx.SendAsync(PacketType.GameClientPremiumBattlepassReward, reply);
    }
}
