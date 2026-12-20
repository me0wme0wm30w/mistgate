using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.DeadValley;

/// <summary>
/// One live Dead Valley battle (the participants of a valley zone). Fighters are spread over the teams as they arrive
/// (the team with the fewest members, lowest number first); a team's score is the sum of its members' scores and teams
/// rank by score (equal scores share a rank). Callers lock the battle around changes.
/// </summary>
public sealed class DeadValleyBattle(long zoneUid, int teamCount)
{
    private readonly Dictionary<long, DeadValleyFighter> _fighters = new();

    public long ZoneUid { get; } = zoneUid;

    /// <summary>DEAD_VALLEY_INFO id of the battle (set by its first fighter).</summary>
    public int InfoId { get; set; }

    /// <summary>When the battle time is over (unix seconds; set by its first fighter); 0 = unknown.</summary>
    public long EndsAt { get; set; }

    /// <summary>Battle time left at <paramref name="now"/> (unix seconds).</summary>
    public long Remaining(long now) => Math.Max(0, EndsAt - now);

    public IReadOnlyCollection<DeadValleyFighter> Fighters => _fighters.Values;

    /// <summary>Some fighter's battle time is still running.</summary>
    public bool Active => _fighters.Values.Any(fighter => !fighter.Finished);

    public DeadValleyFighter? Find(long characterId) => _fighters.GetValueOrDefault(characterId);

    private DeadValleyFighter? Fighting(long characterId) => Find(characterId) is { Finished: false } fighter ? fighter : null;

    /// <summary>Add the player, or point a returning fighter at its new world entity (a finished one starts over).</summary>
    public DeadValleyFighter Join(PlayerEntity player)
    {
        if (_fighters.TryGetValue(player.CharacterId, out var known))
        {
            if (!known.Finished)
            {
                known.Player = player;
                return known;
            }

            _fighters.Remove(player.CharacterId);
        }

        var team = Enumerable.Range(1, teamCount)
            .OrderBy(candidate => _fighters.Values.Count(fighter => fighter.Team == candidate))
            .ThenBy(candidate => candidate)
            .First();

        var fighter = DeadValleyFighter.Of(player, team);
        _fighters[player.CharacterId] = fighter;

        return fighter;
    }

    public bool Remove(long characterId) => _fighters.Remove(characterId);

    /// <summary>Put a saved fighter back (restart), keeping its team and points.</summary>
    public void Restore(DeadValleyFighter fighter) => _fighters[fighter.CharacterId] = fighter;

    /// <summary>Two different fighters still fighting, on the same team.</summary>
    public bool AreTeammates(long characterId, long otherId) =>
        characterId != otherId && Fighting(characterId) is { } fighter && Fighting(otherId)?.Team == fighter.Team;

    /// <summary>Two fighters still fighting, on different teams.</summary>
    public bool AreEnemies(long characterId, long otherId) =>
        Fighting(characterId) is { } fighter && Fighting(otherId) is { } other && other.Team != fighter.Team;

    public IEnumerable<DeadValleyFighter> TeamOf(int team) => _fighters.Values.Where(fighter => fighter.Team == team);

    public int TeamScore(int team) => TeamOf(team).Sum(fighter => fighter.Score);

    /// <summary>Teams that have at least one fighter.</summary>
    public IReadOnlyList<int> Teams() => _fighters.Values.Select(fighter => fighter.Team).Distinct().Order().ToList();

    public int TeamRank(int team)
    {
        var score = TeamScore(team);

        return 1 + Teams().Count(other => TeamScore(other) > score);
    }

    /// <summary>The best scorer of the teams ranked within <paramref name="teamRankLimit"/>; nobody before any point.</summary>
    public DeadValleyFighter? Mvp(int teamRankLimit)
    {
        return _fighters.Values
            .Where(fighter => fighter.Score > 0 && TeamRank(fighter.Team) <= teamRankLimit)
            .OrderByDescending(fighter => fighter.Score)
            .ThenByDescending(fighter => fighter.Kills)
            .ThenBy(fighter => fighter.Deaths)
            .FirstOrDefault();
    }

    public List<_dead_valley_team_rank> TeamRanks()
    {
        return Teams()
            .Select(team => new _dead_valley_team_rank
            {
                PartyHeaderType = team,
                TeamRank = TeamRank(team),
                TeamScore = TeamScore(team),
            })
            .OrderBy(rank => rank.TeamRank)
            .ToList();
    }

    public List<_dead_valley_team_info> TeamInfos()
    {
        return Teams()
            .Select(team =>
            {
                var info = new _dead_valley_team_info { PartyHeaderType = team };
                info.CharacterUidList.AddRange(TeamOf(team).Select(fighter => fighter.CharacterId));

                return info;
            })
            .ToList();
    }

    /// <summary>Final standings: every team with its members ranked by score inside the team.</summary>
    public List<_deadvalley_team_result> Results(long mvpCharacterId)
    {
        return Teams()
            .Select(team => TeamResult(team, mvpCharacterId))
            .OrderBy(result => result.TeamRank)
            .ToList();
    }

    private _deadvalley_team_result TeamResult(int team, long mvpCharacterId)
    {
        var result = new _deadvalley_team_result
        {
            PartyHeaderType = team,
            TeamRank = TeamRank(team),
            TeamScore = TeamScore(team),
        };

        var members = TeamOf(team).OrderByDescending(fighter => fighter.Score).ToList();
        result.PlayerResultList.AddRange(members.Select((fighter, index) => new _deadvalley_player_result
        {
            IsMvp = fighter.CharacterId == mvpCharacterId,
            NickName = fighter.Name,
            ClassId = fighter.ClassId,
            WorldId = fighter.WorldId,
            PlayerRankInTeam = index + 1,
            PlayerTotalScore = fighter.Score,
            PlayerBattleScore = fighter.Score,
            SubScore = fighter.Kills,
        }));

        return result;
    }
}
