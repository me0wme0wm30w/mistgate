namespace Mistgate.Game.DeadValley;

/// <summary>One Dead Valley fighter as saved: who it is, its team and its points.</summary>
public sealed record SavedDeadValleyFighter(
    long CharacterId,
    int Team,
    string Name,
    int ClassId,
    int WorldId,
    int Score,
    int Kills,
    int Deaths,
    bool Finished)
{
    public static SavedDeadValleyFighter Of(DeadValleyFighter fighter) => new(
        fighter.CharacterId,
        fighter.Team,
        fighter.Name,
        fighter.ClassId,
        fighter.WorldId,
        fighter.Score,
        fighter.Kills,
        fighter.Deaths,
        fighter.Finished);

    public DeadValleyFighter ToFighter() => new()
    {
        CharacterId = CharacterId,
        Team = Team,
        Name = Name,
        ClassId = ClassId,
        WorldId = WorldId,
        Score = Score,
        Kills = Kills,
        Deaths = Deaths,
        Finished = Finished,
    };
}
