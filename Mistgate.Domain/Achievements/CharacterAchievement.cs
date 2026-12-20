namespace Mistgate.Domain.Achievements;

/// <summary>
/// An achievement whose reward was claimed (ACHIEVEMENT.AchievementId). Repeatable ones count claims.
/// </summary>
public sealed class CharacterAchievement
{
    public long CharacterId { get; set; }
    public int AchievementId { get; set; }
    public int GroupId { get; set; }
    public int Grade { get; set; }
    public int RewardCount { get; set; } = 1;
    public DateTime RewardedAt { get; set; } = DateTime.UtcNow;
}
