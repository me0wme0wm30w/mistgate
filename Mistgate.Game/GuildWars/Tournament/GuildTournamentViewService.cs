using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.GuildWars;
using Mistgate.Game.Guilds;
using Mistgate.Protocol;

namespace Mistgate.Game.GuildWars.Tournament;

/// <summary>
/// What the guild tournament UI shows: the bracket (entries, rounds won, called games), past champions, the running
/// matches' scores, the caller's match (guilds, combat points, fighters) and fighter rankings.
/// </summary>
public sealed class GuildTournamentViewService(
    GuildWarRegistry registry,
    GuildTournamentEntryService entries,
    GuildWarResultService results,
    GuildService guilds)
{
    /// <summary>How many past champions the history shows.</summary>
    private const int HistorySize = 20;

    private IEnumerable<GuildWarBattle> Live => registry.BattlesOf(GuildWarKind.Tournament);

    /// <summary>
    /// WORLD_CLIENT_ACK_GUILD_TOURNAMENT_MATCH_INFO list: entries with r1 index, rounds won and called-game flag.
    /// </summary>
    public async Task<List<_guild_tournament_match_guild_info>> MatchInfoAsync()
    {
        var finished = await CurrentResultsAsync();
        var matches = new List<_guild_tournament_match_guild_info>();

        foreach (var entry in await entries.EntriesAsync())
        {
            var guild = await guilds.FindAsync(entry.GuildId);
            if (guild is null)
            {
                continue;
            }

            var calledGame = finished.Any(result =>
                result.CalledGame && (result.WinnerGuildId == guild.Id || result.LoserGuildId == guild.Id));

            matches.Add(new _guild_tournament_match_guild_info
            {
                GuildInfo = GuildWarViews.TournamentGuild(guild),
                R1MatchIndex = matches.Count + 1,
                WinRound = finished.Count(result => result.WinnerGuildId == guild.Id),
                IsCalledGame = calledGame,
            });
        }

        return matches;
    }

    /// <summary>Results of the cycle the tournament is in (or its latest one).</summary>
    public async Task<List<GuildWarResult>> CurrentResultsAsync()
    {
        const int siteId = GuildTournamentService.SiteId;

        var segment = registry.Current(GuildWarKind.Tournament, siteId);
        var cycle = segment.Phase == GuildWarPhase.Idle ? 0 : segment.ResultCycle;

        // A forced run that has no results yet still shows the last real tournament.
        var useLatest = cycle == 0
            || (segment.Forced && (await results.OfCycleAsync(GuildWarKind.Tournament, siteId, cycle)).Count == 0);

        if (useLatest)
        {
            cycle = await results.LatestCycleAsync(GuildWarKind.Tournament);
        }

        return await results.OfCycleAsync(GuildWarKind.Tournament, siteId, cycle);
    }

    /// <summary>
    /// WORLD_CLIENT_ACK_GUILD_TOURNAMENT_HISTORY_GUILD_INFO: past champions (final round winners), newest first.
    /// </summary>
    public async Task<List<_guild_tournament_history_guild_info>> HistoryAsync()
    {
        var finalRound = guilds.Data.Table("GUILD_TOURNAMENT_ROUND").Rows.Count;

        var finals = await guilds.Db.Set<GuildWarResult>()
            .Where(result => result.Kind == (int)GuildWarKind.Tournament
                && result.Round == finalRound
                && result.Cycle > 0)
            .OrderByDescending(result => result.Cycle)
            .Take(HistorySize)
            .ToListAsync();

        var champions = new List<_guild_tournament_history_guild_info>();

        foreach (var final in finals)
        {
            var winner = await guilds.FindAsync(final.WinnerGuildId);
            if (winner is null)
            {
                continue;
            }

            champions.Add(new _guild_tournament_history_guild_info
            {
                Num = entries.TournamentNum(final.Cycle, false),
                GuildInfo = GuildWarViews.TournamentGuild(winner),
            });
        }

        return champions;
    }

    /// <summary>
    /// WORLD_CLIENT_ACK_GUILD_TOURNAMENT_GUILD_SCORE_INFO: every running match (zone index = match slot) with both
    /// scores.
    /// </summary>
    public async Task<List<_guild_tournament_zone_score_info>> ScoreInfoAsync(int worldId)
    {
        var scores = new List<_guild_tournament_zone_score_info>();

        var visibleBattles = Live
            .Where(battle => battle.WorldId == 0 || worldId == 0 || battle.WorldId == worldId)
            .OrderBy(battle => battle.Slot);

        foreach (var battle in visibleBattles)
        {
            var guildIds = GuildsByCamp(battle);
            if (guildIds.Count < 2)
            {
                continue;
            }

            var guildA = await guilds.FindAsync(guildIds[0]);
            if (guildA is null)
            {
                continue;
            }

            var guildB = await guilds.FindAsync(guildIds[1]);
            if (guildB is null)
            {
                continue;
            }

            scores.Add(new _guild_tournament_zone_score_info
            {
                ZoneIndex = battle.Slot,
                GuildInfoA = GuildWarViews.TournamentGuild(guildA),
                ScoreA = (uint)battle.GuildScore.GetValueOrDefault(guildA.Id),
                GuildInfoB = GuildWarViews.TournamentGuild(guildB),
                ScoreB = (uint)battle.GuildScore.GetValueOrDefault(guildB.Id),
            });
        }

        return scores;
    }

    /// <summary>
    /// WORLD_CLIENT_ACK_GUILD_TOURNAMENT_BATTLE_INFO for the caller's guild: its match (both guilds, combat point,
    /// score) and fighters.
    /// </summary>
    public async Task<WORLD_CLIENT_ACK_GUILD_TOURNAMENT_BATTLE_INFO> BattleInfoAsync(long? characterId)
    {
        var reply = new WORLD_CLIENT_ACK_GUILD_TOURNAMENT_BATTLE_INFO();

        if (await guilds.MineAsync(characterId) is not (var myGuild, _))
        {
            return reply;
        }

        var battle = Live.FirstOrDefault(candidate => candidate.Guilds.ContainsKey(myGuild.Id));
        if (battle is null)
        {
            return reply;
        }

        foreach (var guildId in GuildsByCamp(battle))
        {
            var guild = await guilds.FindAsync(guildId);
            if (guild is null)
            {
                continue;
            }

            reply.GuildTournamentBattleGuildInfoList.Add(new _guild_tournament_battle_guild_info
            {
                GuildInfo = GuildWarViews.TournamentGuild(guild),
                GuildCombatPoint = await guilds.TotalCombatPointAsync(guild.Id),
                Score = (uint)battle.GuildScore.GetValueOrDefault(guild.Id),
            });
        }

        var fighters = battle.Users.Values
            .Where(user => user.GuildId == myGuild.Id && battle.Zone.Players.ContainsKey(user.CharacterId))
            .Select(user => new _guild_tournament_battle_user_info { UserName = user.Name });

        reply.GuildTournamentBattleUserInfoList.AddRange(fighters);

        return reply;
    }

    /// <summary>The caller's match ranking (GAME_CLIENT_ACK_GUILD_TOURNAMENT_RANK_INFO).</summary>
    public IEnumerable<_guild_tournament_user_ranking_info> RankOf(long? characterId)
    {
        if (characterId is not { } id)
        {
            return [];
        }

        var battle = registry.BattleOf(id);

        return battle is { Kind: GuildWarKind.Tournament } ? GuildWarViews.TournamentRanking(battle) : [];
    }

    private static List<long> GuildsByCamp(GuildWarBattle battle)
    {
        return battle.Guilds
            .OrderBy(entry => entry.Value)
            .Select(entry => entry.Key)
            .ToList();
    }
}
