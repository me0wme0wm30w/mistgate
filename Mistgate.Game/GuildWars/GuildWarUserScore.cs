namespace Mistgate.Game.GuildWars;

/// <summary>One fighter's score on a battlefield (_guild_tournament_user_ranking_info / _sabuk_user_ranking_info / _siege_ranking_info).</summary>
public sealed class GuildWarUserScore
{
    public required long CharacterId { get; init; }
    public required string Name { get; init; }
    public long GuildId { get; set; }
    public int Camp { get; set; }
    public int ClassId { get; init; }
    public uint PlayerKill { get; set; }
    public uint Occupation { get; set; }
    public uint MonsterKill { get; set; }

    /// <summary>Unix seconds of the first point (ranking tie-break).</summary>
    public long FirstScoreAt { get; set; }

    public uint Total => PlayerKill + Occupation + MonsterKill;

    public void Add(uint playerKill, uint occupation, uint monsterKill, long now)
    {
        if (FirstScoreAt == 0 && playerKill + occupation + monsterKill > 0)
        {
            FirstScoreAt = now;
        }

        PlayerKill += playerKill;
        Occupation += occupation;
        MonsterKill += monsterKill;
    }
}
