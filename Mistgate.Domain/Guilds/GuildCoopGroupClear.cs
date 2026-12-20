namespace Mistgate.Domain.Guilds;

/// <summary>A mission group the guild has completed and the coop boss summons it has earned and not used yet.</summary>
public sealed class GuildCoopGroupClear
{
    public long GuildId { get; set; }

    public int GroupId { get; set; }

    public int SummonCount { get; set; }
}
