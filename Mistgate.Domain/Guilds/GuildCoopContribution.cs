namespace Mistgate.Domain.Guilds;

/// <summary>Coop points one member brought to the guild's current mission group.</summary>
public sealed class GuildCoopContribution
{
    public long GuildId { get; set; }

    public long CharacterId { get; set; }

    public long Point { get; set; }
}
