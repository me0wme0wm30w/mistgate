namespace Mistgate.Game.Arena;

/// <summary>A live Arena match as saved: its instance, field, round, phase clock, round wins and fighters.</summary>
public sealed record SavedArenaMatch(
    long Uid,
    int FieldId,
    long PartyUid,
    int Round,
    ArenaPhase Phase,
    long PhaseEndsAt,
    int Winner,
    int TeamOneWins,
    int TeamTwoWins,
    List<SavedArenaFighter> Fighters)
{
    public static SavedArenaMatch Of(ArenaMatch match) => new(
        match.Uid,
        match.Field.Id,
        match.PartyUid,
        match.Round,
        match.Phase,
        match.PhaseEndsAt,
        match.Winner,
        match.Wins(1),
        match.Wins(2),
        match.Fighters.Select(SavedArenaFighter.Of).ToList());

    public ArenaMatch ToMatch(ArenaField field)
    {
        var match = new ArenaMatch(Uid, field, PartyUid)
        {
            Round = Round,
            Phase = Phase,
            PhaseEndsAt = PhaseEndsAt,
            Winner = Winner,
        };

        match.SetWins(1, TeamOneWins);
        match.SetWins(2, TeamTwoWins);

        foreach (var fighter in Fighters)
        {
            match.Add(fighter.ToFighter());
        }

        return match;
    }
}
