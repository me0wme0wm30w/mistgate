namespace Mistgate.Domain.Ranking;

/// <summary>A claimed ranking reward (RANKING_REWARD) for one ranking type and UTC day.</summary>
public sealed class RankingRewardClaim
{
    public long CharacterId { get; set; }
    public int RankingType { get; set; }

    /// <summary>UTC day of the claim (yyyyMMdd).</summary>
    public int Day { get; set; }
}
