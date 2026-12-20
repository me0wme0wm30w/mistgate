using Mistgate.Game.Achievements;
using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Achievement;

/// <summary>
/// CLIENT_GAME_REPEAT_ACHIEVEMENT_REWARD: claim achievement rewards. Each claimed one is pushed as
/// GAME_CLIENT_SYNC_REWARD_ACHIVEMENT (balances + items), then GAME_CLIENT_REWARD_ACHIEVEMENT_LIST_RESULT reports the
/// batch (stops at the first failure).
/// </summary>
[Packet(PacketType.ClientGameRepeatAchievementReward)]
public sealed class RepeatAchievementRewardHandler(AchievementService achievements, CharacterService characters)
    : PacketHandler<CLIENT_GAME_REPEAT_ACHIEVEMENT_REWARD>
{
    public override Task HandleAsync(PacketContext ctx, CLIENT_GAME_REPEAT_ACHIEVEMENT_REWARD req) =>
        AchievementRewardBatch.ClaimAsync(ctx, achievements, characters, req.AchievementIdList, repeat: true);
}
