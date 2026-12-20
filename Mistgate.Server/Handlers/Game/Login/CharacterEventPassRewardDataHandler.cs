using Mistgate.Domain.Content;
using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Login;

/// <summary>
/// CLIENT_GAME_CHARACTER_EVENT_PASS_REWARD_DATA -> claimed event pass rewards (ContentProgress ep.reward).
/// </summary>
[Packet(PacketType.ClientGameCharacterEventPassRewardData)]
public sealed class CharacterEventPassRewardDataHandler(ContentProgressService content)
    : PacketHandler<CLIENT_GAME_CHARACTER_EVENT_PASS_REWARD_DATA>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHARACTER_EVENT_PASS_REWARD_DATA req)
    {
        var reply = new GAME_CLIENT_CHARACTER_EVENT_PASS_REWARD_DATA();

        if (ctx.Session.CharacterId is { } characterId)
        {
            var rewards = await content.ListAsync(characterId, ContentKinds.EventPassReward);

            reply.CharacterEventPassRewardList.AddRange(rewards
                .Where(reward => reward.Value > 0)
                .Select(reward => new _character_event_pass_reward_info
                {
                    EventPassRewardId = (int)reward.Key,
                    EventPassUserEventId = (int)reward.Value2,
                    GroupType = (int)reward.Value,
                }));
        }

        await ctx.SendAsync(PacketType.GameClientCharacterEventPassRewardData, reply);
    }
}
