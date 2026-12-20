using Mistgate.Game.Achievements;
using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Achievement;

/// <summary>
/// Claims a batch of achievement rewards: each claimed one is pushed as GAME_CLIENT_SYNC_REWARD_ACHIVEMENT (balances +
/// items), then GAME_CLIENT_REWARD_ACHIEVEMENT_LIST_RESULT reports the batch (stops at the first failure).
/// </summary>
public static class AchievementRewardBatch
{
    public static async Task ClaimAsync(
        PacketContext ctx,
        AchievementService achievements,
        CharacterService characters,
        IEnumerable<uint> achievementIds,
        bool repeat)
    {
        var result = new GAME_CLIENT_REWARD_ACHIEVEMENT_LIST_RESULT { SuccessAll = true };

        if (ctx.Session.CharacterId is not { } characterId
            || await characters.FindAsync(characterId) is not { } character)
        {
            result.SuccessAll = false;
            result.ErrorId = (uint)PacketError.CommonNotExistsCharacter;
            await ctx.SendAsync(PacketType.GameClientRewardAchievementListResult, result);
            return;
        }

        var pushes = new List<GAME_CLIENT_SYNC_REWARD_ACHIVEMENT>();
        foreach (var achievementId in achievementIds)
        {
            var claim = await achievements.ClaimAsync(characterId, character.ClassId, (int)achievementId, repeat);
            if (claim.Error != 0)
            {
                result.SuccessAll = false;
                result.ErrorId = (uint)claim.Error;
                result.ErrorReasonAchievementId = achievementId;
                break;
            }

            result.AchievementIdList.Add(achievementId);

            var sync = new GAME_CLIENT_SYNC_REWARD_ACHIVEMENT { AchievementId = achievementId };
            sync.CostInfoList.AddRange(claim.Bag.CostInfos);
            pushes.Add(sync);

            await achievements.SaveAsync();
            sync.RewardItemList.AddRange(claim.Bag.ItemViews);
        }

        foreach (var push in pushes)
        {
            await ctx.SendAsync(PacketType.GameClientSyncRewardAchivement, push);
        }

        await ctx.SendAsync(PacketType.GameClientRewardAchievementListResult, result);
    }
}
