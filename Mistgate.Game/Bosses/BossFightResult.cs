namespace Mistgate.Game.Bosses;

/// <summary>
/// The final ranking of a killed world / event boss in one zone, what each contributor received and who landed the last
/// hit; viewable until <see cref="ExpiresAt"/>.
/// </summary>
public sealed record BossFightResult(
    long ZoneUid,
    BossStanding Standing,
    string LastAttacker,
    IReadOnlyDictionary<long, BossReward> Rewards,
    DateTime ExpiresAt)
{
    public BossReward? RewardOf(long characterId) => Rewards.GetValueOrDefault(characterId);
}
