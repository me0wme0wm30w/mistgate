using Mistgate.Game.Passes;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Event;

/// <summary>
/// CLIENT_GAME_MISSION_PASS_REQUEST_REWARD {EventId, GroupId, MissionPassStep} -> grants the step reward
/// -> GAME_CLIENT_MISSION_PASS_REQUEST_REWARD.
/// </summary>
[Packet(PacketType.ClientGameMissionPassRequestReward)]
public sealed class MissionPassRequestRewardHandler(MissionPassService passes)
    : PacketHandler<CLIENT_GAME_MISSION_PASS_REQUEST_REWARD>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_MISSION_PASS_REQUEST_REWARD req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var (result, bag, step, moreAvailable) =
            await passes.MissionPassRewardAsync(characterId, req.EventId, req.GroupId, req.MissionPassStep);

        var reply = new GAME_CLIENT_MISSION_PASS_REQUEST_REWARD
        {
            Result = result,
            EventId = req.EventId,
            GroupId = req.GroupId,
            ResultStep = step,
            RewardAvailable = moreAvailable ? 1 : 0,
        };
        reply.CostInfo.AddRange(bag.CostInfos);
        reply.ItemInfo.AddRange(bag.ItemViews);
        reply.RewardCostInfo.AddRange(bag.GrantedCostBalances);
        reply.RewardItemInfo.AddRange(bag.Granted);

        await ctx.SendAsync(PacketType.GameClientMissionPassRequestReward, reply);
    }
}
