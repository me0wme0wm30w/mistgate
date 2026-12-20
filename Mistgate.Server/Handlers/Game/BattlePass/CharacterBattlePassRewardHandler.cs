using Mistgate.Game.Passes;
using Mistgate.Game.Rewards;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.BattlePass;

/// <summary>
/// CLIENT_GAME_CHARACTER_BATTLE_PASS_REWARD {RequestBattlePassIdList} -> grants BATTLE_PASS_REWARD rows (points + tier
/// checked) -> GAME_CLIENT_CHARACTER_BATTLE_PASS_REWARD_DATA (+ item/currency pushes).
/// </summary>
[Packet(PacketType.ClientGameCharacterBattlePassReward)]
public sealed class CharacterBattlePassRewardHandler(PassService passes)
    : PacketHandler<CLIENT_GAME_CHARACTER_BATTLE_PASS_REWARD>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHARACTER_BATTLE_PASS_REWARD req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var (result, bag) = await passes.RewardAsync(characterId, PassService.Battle, req.RequestBattlePassIdList);
        if (result != 0)
        {
            ctx.Log.LogDebug("battle pass reward: {Result}", result);
        }

        var claimed = await passes.ClaimedAsync(characterId, PassService.Battle);

        var reply = new GAME_CLIENT_CHARACTER_BATTLE_PASS_REWARD_DATA();
        reply.CharacterBattlePassRewardList.AddRange(claimed.Select(reward => new _character_battle_pass_reward_info
        {
            BattlePassRewardId = (int)reward.Key,
            BattlePassInfoUid = (ulong)reward.Value2,
        }));

        await ctx.SendAsync(PacketType.GameClientCharacterBattlePassRewardData, reply);
        await RewardPush.SendAsync(ctx, bag);
    }
}
