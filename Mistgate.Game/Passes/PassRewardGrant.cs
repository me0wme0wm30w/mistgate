using Mistgate.Game.Rewards;
using Mistgate.GameData;

namespace Mistgate.Game.Passes;

/// <summary>Pass reward rows list one item per class; this grants the character's one.</summary>
internal static class PassRewardGrant
{
    public static async Task GrantForClassAsync(
        RewardService rewards,
        long characterId,
        int classId,
        CsvRow reward,
        RewardBag bag)
    {
        var itemIds = RewardService.Longs(reward, "RewardId");
        if (itemIds.Length == 0)
        {
            return;
        }

        var itemId = itemIds[Math.Clamp(classId - 1, 0, itemIds.Length - 1)];

        await rewards.GrantAsync(characterId, itemId, reward.Long("RewardCount"), bag, reward.Int("RewardType"));
    }
}
