namespace Mistgate.Domain.Guilds;

public enum GuildJoinRequestKind
{
    /// <summary>The guild invited the character.</summary>
    Invite = 1,

    /// <summary>The character applied to the guild.</summary>
    Applicant = 2,
}
