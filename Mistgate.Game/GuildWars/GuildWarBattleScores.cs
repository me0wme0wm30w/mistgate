namespace Mistgate.Game.GuildWars;

/// <summary>
/// The standing of a running war battle as saved: which battle (kind, site, round, slot, cycle, world), the guilds and
/// their camps and scores, every fighter's points, tactic points and who holds the objective. A battle opened again
/// after a restart takes these over (<see cref="ApplyTo"/>).
/// </summary>
public sealed record GuildWarBattleScores(
    GuildWarKind Kind,
    int SiteId,
    int Round,
    int Slot,
    long Cycle,
    bool Forced,
    int WorldId,
    Dictionary<long, int> Guilds,
    Dictionary<long, long> GuildScore,
    List<GuildWarUserScore> Users,
    Dictionary<long, int> TacticPoints,
    long HolderGuildId,
    long HolderSince)
{
    public static GuildWarBattleScores Of(GuildWarBattle battle) => new(
        battle.Kind,
        battle.SiteId,
        battle.Round,
        battle.Slot,
        battle.Cycle,
        battle.Forced,
        battle.WorldId,
        new Dictionary<long, int>(battle.Guilds),
        new Dictionary<long, long>(battle.GuildScore),
        battle.Users.Values.ToList(),
        new Dictionary<long, int>(battle.TacticPoints),
        battle.HolderGuildId,
        battle.HolderSince);

    /// <summary>The same battle of the same war cycle.</summary>
    public bool Matches(GuildWarBattle battle)
    {
        return battle.Kind == Kind
            && battle.SiteId == SiteId
            && battle.Round == Round
            && battle.Slot == Slot
            && battle.Cycle == Cycle
            && battle.Forced == Forced
            && battle.WorldId == WorldId;
    }

    /// <summary>Carry the saved standing over to the reopened battle (camps it already set are kept).</summary>
    public void ApplyTo(GuildWarBattle battle)
    {
        foreach (var (guildId, camp) in Guilds)
        {
            battle.Guilds.TryAdd(guildId, camp);
        }

        foreach (var (guildId, score) in GuildScore)
        {
            battle.GuildScore[guildId] = score;
        }

        foreach (var user in Users)
        {
            battle.Users[user.CharacterId] = user;
        }

        foreach (var (guildId, points) in TacticPoints)
        {
            battle.TacticPoints[guildId] = points;
        }

        if (battle.HolderGuildId == 0)
        {
            battle.HolderGuildId = HolderGuildId;
            battle.HolderSince = HolderSince;
        }
    }
}
