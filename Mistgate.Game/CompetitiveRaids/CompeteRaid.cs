namespace Mistgate.Game.CompetitiveRaids;

/// <summary>
/// One Competitive Raid, played in its own instance (<see cref="Uid"/> = the instance uid) by the two teams of one
/// Competitive Raid party. The team whose member lands the last hit on the boss wins; when the fight time runs out first
/// nobody does. Callers lock the raid around changes.
/// </summary>
public sealed class CompeteRaid(long uid, CompeteRaidDef def, long partyUid)
{
    private readonly Dictionary<long, CompeteRaider> _raiders = new();

    public long Uid { get; } = uid;

    public CompeteRaidDef Def { get; } = def;

    public long PartyUid { get; } = partyUid;

    /// <summary>One phase step at a time (the tick and the boss's death may both try to end the fight).</summary>
    public SemaphoreSlim Gate { get; } = new(1, 1);

    public CompeteRaidPhase Phase { get; set; } = CompeteRaidPhase.Waiting;

    /// <summary>When the current phase is over (unix seconds).</summary>
    public long PhaseEndsAt { get; set; }

    /// <summary>The team that landed the last hit on the boss (0 = none yet, or the time ran out).</summary>
    public int Winner { get; set; }

    /// <summary>The raider named MVP of the result (0 = none).</summary>
    public long MvpId { get; set; }

    /// <summary>The boss's monster uid once it appeared (0 = not yet).</summary>
    public ulong BossUid { get; set; }

    public IReadOnlyCollection<CompeteRaider> Raiders => _raiders.Values;

    public CompeteRaider? Find(long characterId) => _raiders.GetValueOrDefault(characterId);

    public void Add(CompeteRaider raider) => _raiders[raider.CharacterId] = raider;

    /// <summary>Two raiders of opposite teams while the boss is fought or its rewards are scrambled for.</summary>
    public bool AreEnemies(long characterId, long otherId)
    {
        var contested = Phase is CompeteRaidPhase.Fighting or CompeteRaidPhase.Rewarding;

        return contested
            && Find(characterId) is { Left: false } raider
            && Find(otherId) is { Left: false } other
            && raider.Team != other.Team;
    }

    /// <summary>
    /// The MVP: the raider of the winning team (of every raider when nobody won) with the most PvP defeats, then the most
    /// damage to the boss; nobody when no raider did either.
    /// </summary>
    public CompeteRaider? PickMvp()
    {
        return _raiders.Values
            .Where(raider => !raider.Left && (Winner == 0 || raider.Team == Winner))
            .Where(raider => raider.PvpKills > 0 || raider.BossDamage > 0)
            .OrderByDescending(raider => raider.PvpKills)
            .ThenByDescending(raider => raider.BossDamage)
            .ThenBy(raider => raider.CharacterId)
            .FirstOrDefault();
    }
}
