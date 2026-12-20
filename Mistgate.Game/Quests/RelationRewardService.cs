using Mistgate.Domain.Content;
using Mistgate.Game.Characters;
using Mistgate.Game.Rewards;
using Mistgate.GameData;
using Mistgate.GameData.Quests;
using Mistgate.Protocol;

namespace Mistgate.Game.Quests;

/// <summary>
/// Mystery episode rewards (QUEST_RELATION_REWARD): an episode's reward can be claimed once, after every relation quest
/// of its RelationIDGroup is finished (<see cref="RelationQuestService"/>). Claims persist (kind relation.reward).
/// </summary>
public sealed class RelationRewardService(GameTables data, ContentProgressService progress, RelationQuestService relations)
{
    /// <summary>Quest type of the relation (Mystery) quests.</summary>
    public const int RelationQuestType = QuestTable.RelationQuestType;

    public CsvRow? Episode(int rewardIndex) => data.Table("QUEST_RELATION_REWARD").Find("RelationRewardId", rewardIndex);

    /// <summary>
    /// 0 when the episode can be claimed now, else why not: EVENT_PASS_ALREADY_REWARD ("You have already received the
    /// reward.") or QUESTDAILY_NOT_CLEAR ("You have not completed it yet.").
    /// </summary>
    public async Task<int> ClaimErrorAsync(long characterId, CsvRow episode)
    {
        var claimed = await progress.FindAsync(characterId, ContentKinds.RelationReward, episode.Int("RelationRewardId"));
        if (claimed is { Value: > 0 })
        {
            return (int)PacketError.EventPassAlreadyReward;
        }

        var relationIds = RewardService.Longs(episode, "RelationIDGroup").Where(id => id > 0).Select(id => (int)id).ToArray();
        var allFinished = relationIds.Length > 0 && await relations.FinishedAsync(characterId, relationIds);

        return allFinished ? 0 : (int)PacketError.QuestdailyNotClear;
    }

    /// <summary>Records the claim (tracked: the caller saves).</summary>
    public async Task MarkClaimedAsync(long characterId, CsvRow episode)
    {
        var claim = await progress.GetAsync(characterId, ContentKinds.RelationReward, episode.Int("RelationRewardId"));
        claim.Value = 1;
        claim.Time = UnixTime.Now;
        ContentProgressService.Touch(claim);
    }

    /// <summary>The reward indexes the character has claimed.</summary>
    public async Task<List<int>> ClaimedAsync(long characterId)
    {
        var claims = await progress.ListAsync(characterId, ContentKinds.RelationReward);

        return claims.Where(claim => claim.Value > 0).Select(claim => (int)claim.Key).ToList();
    }
}
