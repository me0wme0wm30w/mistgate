using Mistgate.Domain.Content;
using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Login;

/// <summary>
/// CLIENT_GAME_CHARACTER_BATTLE_PASS_REWARD_DATA -> claimed battle pass rewards (ContentProgress bp.reward).
/// </summary>
[Packet(PacketType.ClientGameCharacterBattlePassRewardData)]
public sealed class CharacterBattlePassRewardDataHandler(ContentProgressService content)
    : PacketHandler<CLIENT_GAME_CHARACTER_BATTLE_PASS_REWARD_DATA>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHARACTER_BATTLE_PASS_REWARD_DATA req)
    {
        var reply = new GAME_CLIENT_CHARACTER_BATTLE_PASS_REWARD_DATA();

        if (ctx.Session.CharacterId is { } characterId)
        {
            var rewards = await content.ListAsync(characterId, ContentKinds.BattlePassReward);

            reply.CharacterBattlePassRewardList.AddRange(rewards
                .Where(reward => reward.Value > 0)
                .Select(reward => new _character_battle_pass_reward_info
                {
                    BattlePassRewardId = (int)reward.Key,
                    BattlePassInfoUid = (ulong)reward.Value2,
                }));
        }

        await ctx.SendAsync(PacketType.GameClientCharacterBattlePassRewardData, reply);
    }
}
