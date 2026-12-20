namespace Mistgate.Domain.Guilds;

/// <summary>Progress of one guild development node (GUILD_DEV_LEVEL.DevId).</summary>
public sealed class GuildDevelop
{
    public long GuildId { get; set; }
    public int DevId { get; set; }
    public int Level { get; set; }
    public int Exp { get; set; }

    /// <summary>Unix seconds when a running level-up finishes; 0 = none.</summary>
    public long LevelupEndAt { get; set; }

    public int LevelupMaxTime { get; set; }

    /// <summary>Unix seconds when an active guild skill ends; 0 = none.</summary>
    public long SkillEndAt { get; set; }

    public int SkillPoint { get; set; }
}
