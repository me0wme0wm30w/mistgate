namespace Mistgate.Game.CompetitiveRaids;

/// <summary>
/// A live Competitive Raid as saved: its instance, dungeon, phase clock, result and raiders. Its boss starts over with
/// the instance's monsters.
/// </summary>
public sealed record SavedCompeteRaid(
    long Uid,
    int DungeonId,
    long PartyUid,
    CompeteRaidPhase Phase,
    long PhaseEndsAt,
    int Winner,
    long MvpId,
    List<SavedCompeteRaider> Raiders)
{
    public static SavedCompeteRaid Of(CompeteRaid raid) => new(
        raid.Uid,
        raid.Def.DungeonId,
        raid.PartyUid,
        raid.Phase,
        raid.PhaseEndsAt,
        raid.Winner,
        raid.MvpId,
        raid.Raiders.Select(SavedCompeteRaider.Of).ToList());

    public CompeteRaid ToRaid(CompeteRaidDef def)
    {
        var raid = new CompeteRaid(Uid, def, PartyUid)
        {
            Phase = Phase,
            PhaseEndsAt = PhaseEndsAt,
            Winner = Winner,
            MvpId = MvpId,
        };

        foreach (var raider in Raiders)
        {
            raid.Add(raider.ToRaider());
        }

        return raid;
    }
}
