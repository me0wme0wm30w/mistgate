namespace Mistgate.Domain.Guilds;

public enum GuildRelationKind
{
    /// <summary>GuildId is allied with TargetGuildId (stored once per side).</summary>
    Alliance = 1,

    /// <summary>GuildId asked TargetGuildId for an alliance.</summary>
    AllianceApplicant = 2,

    /// <summary>GuildId declared hostility on TargetGuildId.</summary>
    Hostility = 3,

    /// <summary>GuildId excludes TargetGuildId from attacks.</summary>
    ExceptAttack = 4,
}
