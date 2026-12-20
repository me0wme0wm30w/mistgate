namespace Mistgate.Game.Ranking;

/// <summary>What a RANKING_CATEGORY ranks by.</summary>
public enum RankingMetric
{
    /// <summary>A category this server keeps no score for (its list is empty and nobody has a rank).</summary>
    None = 0,

    /// <summary>Character combat point.</summary>
    Power = 1,

    /// <summary>Character level, then exp.</summary>
    Level = 2,

    /// <summary>Clan power: the combat points of all members added up.</summary>
    ClanPower = 3,
}
