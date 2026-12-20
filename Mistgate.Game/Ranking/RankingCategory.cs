namespace Mistgate.Game.Ranking;

/// <summary>
/// A RANKING_CATEGORY: power score (10101 all classes, 10102..10109 one class each, class id = category - 10101), level
/// (10401 all, 10402..10409 one class each) or clan power score (20100). Other categories rank scores this server does
/// not keep.
/// </summary>
public readonly record struct RankingCategory(RankingMetric Metric, int ClassId)
{
    public const int PowerAll = 10101;
    public const int LevelAll = 10401;
    public const int ClanPower = 20100;

    private const int ClassCount = 8;

    public bool IsCharacterRanking => Metric is RankingMetric.Power or RankingMetric.Level;

    public static RankingCategory From(int categoryId)
    {
        if (categoryId == ClanPower)
        {
            return new(RankingMetric.ClanPower, 0);
        }

        if (categoryId is >= PowerAll and <= PowerAll + ClassCount)
        {
            return new(RankingMetric.Power, categoryId - PowerAll);
        }

        if (categoryId is >= LevelAll and <= LevelAll + ClassCount)
        {
            return new(RankingMetric.Level, categoryId - LevelAll);
        }

        return new(RankingMetric.None, 0);
    }
}
