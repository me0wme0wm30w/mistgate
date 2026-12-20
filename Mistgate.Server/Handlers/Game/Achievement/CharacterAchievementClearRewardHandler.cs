using Mistgate.Game.Achievements;
using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Achievement;

/// <summary>
/// CLIENT_GAME_CHARACTER_ACHIEVEMENT_CLEAR_REWARD: claim achievement rewards. Each claimed one is pushed as
/// GAME_CLIENT_SYNC_REWARD_ACHIVEMENT (balances + items), then GAME_CLIENT_REWARD_ACHIEVEMENT_LIST_RESULT reports the
/// batch (stops at the first failure).
/// </summary>
[Packet(PacketType.ClientGameCharacterAchievementClearReward)]
public sealed class CharacterAchievementClearRewardHandler(AchievementService achievements, CharacterService characters)
    : PacketHandler<CLIENT_GAME_CHARACTER_ACHIEVEMENT_CLEAR_REWARD>
{
    public override Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHARACTER_ACHIEVEMENT_CLEAR_REWARD req) =>
        AchievementRewardBatch.ClaimAsync(ctx, achievements, characters, req.RequestAchievementIdList, repeat: false);
}
