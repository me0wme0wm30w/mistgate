namespace Mistgate.Game.DeadValley;

/// <summary>One live Dead Valley battle as saved: its valley zone, every fighter, its info and when its time is over.</summary>
public sealed record SavedDeadValleyBattle(long ZoneUid, List<SavedDeadValleyFighter> Fighters, int InfoId = 0, long EndsAt = 0)
{
    /// <summary>The battle as it is now (the caller holds its lock).</summary>
    public static SavedDeadValleyBattle Of(DeadValleyBattle battle) =>
        new(battle.ZoneUid, battle.Fighters.Select(SavedDeadValleyFighter.Of).ToList(), battle.InfoId, battle.EndsAt);

    /// <summary>The saved battle back with its fighters, their teams and points.</summary>
    public DeadValleyBattle ToBattle(int teamCount)
    {
        var battle = new DeadValleyBattle(ZoneUid, teamCount) { InfoId = InfoId, EndsAt = EndsAt };

        foreach (var fighter in Fighters)
        {
            battle.Restore(fighter.ToFighter());
        }

        return battle;
    }
}
