namespace Mistgate.Game.Arena;

/// <summary>
/// One Arena match, played in its own instance (<see cref="Uid"/> = the instance uid) by the two teams of one Arena
/// party. Rounds are fought to the last one standing; a team that wins <see cref="ArenaField.WinsNeeded"/> rounds
/// takes the match, and after the last round the team with more round wins does (equal wins: a draw). Callers lock the
/// match around changes.
/// </summary>
public sealed class ArenaMatch(long uid, ArenaField field, long partyUid)
{
    private readonly Dictionary<long, ArenaFighter> _fighters = new();
    private readonly int[] _wins = new int[2];

    public long Uid { get; } = uid;

    public ArenaField Field { get; } = field;

    public long PartyUid { get; } = partyUid;

    /// <summary>One phase step at a time (the tick and a fighter's fall may both try to end a round).</summary>
    public SemaphoreSlim Gate { get; } = new(1, 1);

    /// <summary>The round being played (1-based).</summary>
    public int Round { get; set; }

    public ArenaPhase Phase { get; set; } = ArenaPhase.Waiting;

    /// <summary>When the current phase is over (unix seconds).</summary>
    public long PhaseEndsAt { get; set; }

    /// <summary>The team that took the match (0 = none yet, or a draw).</summary>
    public int Winner { get; set; }

    public IReadOnlyCollection<ArenaFighter> Fighters => _fighters.Values;

    public ArenaFighter? Find(long characterId) => _fighters.GetValueOrDefault(characterId);

    public void Add(ArenaFighter fighter) => _fighters[fighter.CharacterId] = fighter;

    public IEnumerable<ArenaFighter> TeamOf(int team) => _fighters.Values.Where(fighter => fighter.Team == team);

    public int Wins(int team) => _wins[Math.Clamp(team - 1, 0, 1)];

    public void SetWins(int team, int wins) => _wins[Math.Clamp(team - 1, 0, 1)] = wins;

    public void AddWin(int team) => SetWins(team, Wins(team) + 1);

    /// <summary>Fighters of a team still standing in the round (not down, not gone, present per <paramref name="present"/>).</summary>
    public int Standing(int team, Func<long, bool> present) =>
        TeamOf(team).Count(fighter => !fighter.Down && !fighter.Left && present(fighter.CharacterId));

    /// <summary>Two standing fighters of opposite teams while a round's fight runs.</summary>
    public bool AreEnemies(long characterId, long otherId)
    {
        return Phase == ArenaPhase.Fighting
            && Find(characterId) is { Down: false, Left: false } fighter
            && Find(otherId) is { Down: false, Left: false } other
            && fighter.Team != other.Team;
    }

    /// <summary>A team has the round wins that decide the match, or the last round is played.</summary>
    public bool Decided => Wins(1) >= Field.WinsNeeded || Wins(2) >= Field.WinsNeeded || Round >= Field.Rounds;

    /// <summary>The team with more round wins (0 = equal: a draw).</summary>
    public int Leader => Wins(1) == Wins(2) ? 0 : Wins(1) > Wins(2) ? 1 : 2;

    /// <summary>How the match ended for a fighter (a fighter that left lost).</summary>
    public ArenaResult ResultOf(ArenaFighter fighter)
    {
        if (fighter.Left)
        {
            return ArenaResult.Loss;
        }

        if (Winner == 0)
        {
            return ArenaResult.Draw;
        }

        return fighter.Team == Winner ? ArenaResult.Win : ArenaResult.Loss;
    }
}
