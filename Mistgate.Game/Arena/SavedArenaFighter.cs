namespace Mistgate.Game.Arena;

/// <summary>An Arena fighter as saved with its match.</summary>
public sealed record SavedArenaFighter(
    long CharacterId,
    int Team,
    string Name,
    int ClassId,
    int Level,
    int Kills,
    bool Down,
    bool Left)
{
    public static SavedArenaFighter Of(ArenaFighter fighter) => new(
        fighter.CharacterId,
        fighter.Team,
        fighter.Name,
        fighter.ClassId,
        fighter.Level,
        fighter.Kills,
        fighter.Down,
        fighter.Left);

    public ArenaFighter ToFighter() => new()
    {
        CharacterId = CharacterId,
        Team = Team,
        Name = Name,
        ClassId = ClassId,
        Level = Level,
        Kills = Kills,
        Down = Down,
        Left = Left,
    };
}
