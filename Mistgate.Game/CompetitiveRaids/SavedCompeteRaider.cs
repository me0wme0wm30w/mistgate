namespace Mistgate.Game.CompetitiveRaids;

/// <summary>A Competitive Raid player as saved with its raid.</summary>
public sealed record SavedCompeteRaider(
    long CharacterId,
    int Team,
    string Name,
    int ClassId,
    int Level,
    int PvpKills,
    long BossDamage,
    bool Left,
    bool Rewarded,
    List<(int ItemId, int Count)> Drops)
{
    public static SavedCompeteRaider Of(CompeteRaider raider) => new(
        raider.CharacterId,
        raider.Team,
        raider.Name,
        raider.ClassId,
        raider.Level,
        raider.PvpKills,
        raider.BossDamage,
        raider.Left,
        raider.Rewarded,
        raider.Drops.ToList());

    public CompeteRaider ToRaider() => new()
    {
        CharacterId = CharacterId,
        Team = Team,
        Name = Name,
        ClassId = ClassId,
        Level = Level,
        PvpKills = PvpKills,
        BossDamage = BossDamage,
        Left = Left,
        Rewarded = Rewarded,
        Drops = Drops.ToList(),
    };
}
