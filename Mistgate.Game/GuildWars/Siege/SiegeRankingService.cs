using Mistgate.Domain.GuildWars;
using Mistgate.Game.Guilds;
using Mistgate.Protocol;

namespace Mistgate.Game.GuildWars.Siege;

/// <summary>
/// Siege rankings (_siege_ranking_info): fighters by score, earliest first point first, with their guild mark. Live from a
/// battlefield (with who is still on it) or from a stored result (nobody is on the closed battlefield any more).
/// </summary>
public sealed class SiegeRankingService(GuildService guilds)
{
    private const uint OnField = 1;
    private const uint OffField = 0;

    /// <summary>The ranking of a running or just settled battle.</summary>
    public async Task<List<_siege_ranking_info>> RankAsync(GuildWarBattle battle)
    {
        var ranking = new List<_siege_ranking_info>();

        foreach (var user in GuildWarViews.Ranked(battle))
        {
            var status = battle.Zone.Players.ContainsKey(user.CharacterId) ? OnField : OffField;
            var scores = (user.PlayerKill, user.Occupation, user.MonsterKill);

            ranking.Add(await EntryAsync(user.CharacterId, user.Name, user.GuildId, user.Camp, scores, ranking.Count, status));
        }

        return ranking;
    }

    /// <summary>The ranking of a stored result.</summary>
    public async Task<List<_siege_ranking_info>> RankAsync(IEnumerable<GuildWarResultFighter> fighters)
    {
        var ranking = new List<_siege_ranking_info>();
        var ordered = fighters.OrderByDescending(fighter => fighter.Total).ThenBy(fighter => fighter.FirstScoreAt);

        foreach (var fighter in ordered)
        {
            var scores = (fighter.PlayerKill, fighter.Occupation, fighter.MonsterKill);

            ranking.Add(await EntryAsync(
                fighter.CharacterId, fighter.Name, fighter.GuildId, fighter.Camp, scores, ranking.Count, OffField));
        }

        return ranking;
    }

    private async Task<_siege_ranking_info> EntryAsync(
        long characterId,
        string name,
        long guildId,
        int camp,
        (uint PlayerKill, uint Occupation, uint MonsterKill) scores,
        int ranked,
        uint status)
    {
        var guild = await guilds.FindAsync(guildId);

        return new _siege_ranking_info
        {
            GuildUid = (ulong)guildId,
            UserUid = (ulong)characterId,
            UserName = name,
            GuildCampKind = camp,
            GuildMark = (uint)(guild?.Mark ?? 0),
            GuildMarkEdge = (uint)(guild?.MarkEdge ?? 0),
            Score = scores.PlayerKill + scores.Occupation + scores.MonsterKill,
            Ranking = (uint)ranked + 1,
            PlayerKillScore = scores.PlayerKill,
            OccupationScore = scores.Occupation,
            MonsterKillScore = scores.MonsterKill,
            UserStatus = status,
        };
    }
}
