using Mistgate.Domain.Guilds;
using Mistgate.Protocol;

namespace Mistgate.Game.GuildWars;

/// <summary>Wire views shared by the war packets (guild infos, rankings).</summary>
public static class GuildWarViews
{
    public static _guild_tournament_guild_info TournamentGuild(Guild guild) => new()
    {
        GuildUid = (ulong)guild.Id,
        GuildName = guild.Name,
        MasterName = guild.MasterName,
        GuildMark = (uint)guild.Mark,
        GuildMarkEdge = (uint)guild.MarkEdge,
        WorldId = (uint)guild.WorldId,
    };

    public static _sabuk_guild_info SabukGuild(Guild? guild)
    {
        if (guild is null)
        {
            return new();
        }

        return new()
        {
            GuildUid = (ulong)guild.Id,
            GuildName = guild.Name,
            MasterName = guild.MasterName,
            GuildMark = (uint)guild.Mark,
            GuildMarkEdge = (uint)guild.MarkEdge,
            WorldId = (uint)guild.WorldId,
        };
    }

    /// <summary>Fighters by score, earliest first point first.</summary>
    public static IEnumerable<GuildWarUserScore> Ranked(GuildWarBattle battle) =>
        battle.Users.Values.OrderByDescending(u => u.Total).ThenBy(u => u.FirstScoreAt);

    public static IEnumerable<_guild_tournament_user_ranking_info> TournamentRanking(GuildWarBattle battle) =>
        Ranked(battle).Select(user => new _guild_tournament_user_ranking_info
        {
            GuildUid = (ulong)user.GuildId,
            UserUid = (ulong)user.CharacterId,
            UserName = user.Name,
            FirstScoreGetTime = (ulong)user.FirstScoreAt,
            PlayerKillScore = user.PlayerKill,
            OccupationScore = user.Occupation,
            MonsterKillScore = user.MonsterKill,
        });

    public static IEnumerable<_sabuk_user_ranking_info> SabukRanking(GuildWarBattle battle) =>
        Ranked(battle).Select(user => new _sabuk_user_ranking_info
        {
            GuildUid = (ulong)user.GuildId,
            UserUid = (ulong)user.CharacterId,
            UserName = user.Name,
            FirstScoreGetTime = (ulong)user.FirstScoreAt,
            PlayerKillScore = user.PlayerKill,
            OccupationScore = user.Occupation,
            MonsterKillScore = user.MonsterKill,
        });
}
