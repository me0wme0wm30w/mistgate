using Mistgate.Game.Passes;
using Mistgate.Game.Rewards;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.EventPass;

/// <summary>
/// CLIENT_GAME_CHARACTER_EVENT_PASS_REWARD {RequestEventPassIdList} -> grants event pass rewards (BATTLE_PASS_REWARD)
/// -> GAME_CLIENT_CHARACTER_EVENT_PASS_REWARD_DATA (+ item/currency pushes).
/// </summary>
[Packet(PacketType.ClientGameCharacterEventPassReward)]
public sealed class CharacterEventPassRewardHandler(PassService passes, GameTables data)
    : PacketHandler<CLIENT_GAME_CHARACTER_EVENT_PASS_REWARD>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHARACTER_EVENT_PASS_REWARD req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var (result, bag) = await passes.RewardAsync(characterId, PassService.Event, req.RequestEventPassIdList);
        if (result != 0)
        {
            ctx.Log.LogDebug("event pass reward: {Result}", result);
        }

        var rewards = data.Table("BATTLE_PASS_REWARD");
        var claimed = await passes.ClaimedAsync(characterId, PassService.Event);

        var reply = new GAME_CLIENT_CHARACTER_EVENT_PASS_REWARD_DATA();
        reply.CharacterEventPassRewardList.AddRange(claimed.Select(reward => new _character_event_pass_reward_info
        {
            EventPassRewardId = (int)reward.Key,
            EventPassUserEventId = (int)reward.Value2,
            GroupType = rewards.Find("Id", reward.Key) is { } row ? PassService.Tier(row) : 1,
        }));

        await ctx.SendAsync(PacketType.GameClientCharacterEventPassRewardData, reply);
        await RewardPush.SendAsync(ctx, bag);
    }
}
