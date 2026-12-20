using Mistgate.Game.Growth;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Scripturehall;

/// <summary>
/// CLIENT_GAME_SCRIPTUREHALL_COLLECTION_REWARD {PhaseGroupId} -> grants a completed collection reward once ->
/// GAME_CLIENT_SCRIPTUREHALL_COLLECTION_REWARD.
/// </summary>
[Packet(PacketType.ClientGameScripturehallCollectionReward)]
public sealed class ScripturehallCollectionRewardHandler(ScripturehallService hall, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_SCRIPTUREHALL_COLLECTION_REWARD>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_SCRIPTUREHALL_COLLECTION_REWARD req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        var (result, bag) = await hall.RewardAsync(characterId, req.PhaseGroupId);

        var reply = new GAME_CLIENT_SCRIPTUREHALL_COLLECTION_REWARD
        {
            Result = result,
            PhaseGroupId = req.PhaseGroupId,
            IsReward = result == 0,
        };
        reply.RewardItem.AddRange(bag.Granted);
        reply.RewardCost.AddRange(bag.GrantedCosts);
        reply.UpdateItems.AddRange(bag.ItemViews);
        reply.UpdateCostInfoList.AddRange(bag.CostInfos);
        await ctx.SendAsync(PacketType.GameClientScripturehallCollectionReward, reply);

        if (ctx.Session.CharacterId is { } statsCharacterId)
        {
            await stats.PushAsync(ctx, statsCharacterId);
        }
    }
}
