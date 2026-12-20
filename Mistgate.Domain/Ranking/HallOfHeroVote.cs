namespace Mistgate.Domain.Ranking;

/// <summary>A daily like vote for a character in the hall of heroes.</summary>
public sealed class HallOfHeroVote
{
    public long Id { get; set; }
    public long VoterId { get; set; }
    public long TargetId { get; set; }

    /// <summary>UTC day of the vote (yyyyMMdd); one vote per voter per day.</summary>
    public int Day { get; set; }
}
