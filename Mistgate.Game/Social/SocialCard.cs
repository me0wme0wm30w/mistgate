using Mistgate.Protocol;

namespace Mistgate.Game.Social;

/// <summary>
/// The social side of a character other players see in lists (friends, search, requests): its guild name plate (null
/// = no guild), profile text and the titles it shows.
/// </summary>
public sealed record SocialCard(_guild_name_ui_info? Guild, string Profile, string CustomTitle, int EndlessTitleId)
{
    public static readonly SocialCard None = new(null, "", "", 0);

    public ulong GuildUid => Guild?.GuildUid ?? 0;

    public string GuildName => Guild?.GuildName ?? "";

    public uint GuildMark => Guild?.GuildMark ?? 0;

    public uint GuildMarkEdge => Guild?.GuildMarkEdge ?? 0;
}
