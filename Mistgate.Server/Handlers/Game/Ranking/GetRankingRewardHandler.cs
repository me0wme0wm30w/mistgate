using Mistgate.Game.Ranking;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Ranking;

/// <summary>
/// CLIENT_GAME_GET_RANKING_REWARD -> GAME_CLIENT_GET_RANKING_REWARD: daily reward for the character's rank
/// (RANKING_REWARD).
/// </summary>
[Packet(PacketType.ClientGameGetRankingReward)]
public sealed class GetRankingRewardHandler(RankingService ranking) : PacketHandler<CLIENT_GAME_GET_RANKING_REWARD>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GET_RANKING_REWARD req)
    {
        var reply = new GAME_CLIENT_GET_RANKING_REWARD { Rankingtype = req.Rankingtype };

        if (ctx.Session.CharacterId is not { } characterId)
        {
            reply.Result = (uint)PacketError.CommonNotExistsCharacter;
        }
        else
        {
            var claim = await ranking.ClaimRewardAsync(characterId, (int)req.Rankingtype);

            reply.Result = (uint)claim.Error;
            reply.CostInfo.AddRange(claim.Bag.CostInfos);
            reply.ItemInfo.AddRange(claim.Bag.ItemViews);
            reply.RewardCostInfo.AddRange(claim.Bag.GrantedCostBalances);
            reply.RewardItemInfo.AddRange(claim.Bag.Granted);
        }

        await ctx.SendAsync(PacketType.GameClientGetRankingReward, reply);
    }
}
