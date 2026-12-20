namespace Mistgate.Domain.Guilds;

/// <summary>Custom display name of a member grade (CLIENT_WORLD_GUILD_GRADE_INFO_SET).</summary>
public sealed class GuildGradeName
{
    public long GuildId { get; set; }
    public int Grade { get; set; }
    public string Name { get; set; } = "";
}
