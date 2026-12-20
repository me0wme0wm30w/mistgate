namespace Mistgate.Game.Ranking;

/// <summary>One row of a ranking.</summary>
public sealed record RankingEntry(
    int Rank,
    long CharacterId,
    string Name,
    int ClassId,
    int Level,
    long Value,
    int WorldId);
