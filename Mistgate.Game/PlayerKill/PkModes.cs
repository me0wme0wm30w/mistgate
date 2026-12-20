namespace Mistgate.Game.PlayerKill;

/// <summary>
/// PK_MODE ids by their names: the four a player picks (Peaceful, Lawful, Hostile, Carnage) and the ones the content
/// forces (not HUD-selectable): Duel while dueling, Offense for siege camps, Base on the other guild war battlefields
/// (everyone but the own guild), Match in team matches (Dead Valley, guild tournament), and the locked peaceful mode of
/// stages without PvP.
/// </summary>
public static class PkModes
{
    public const int Peaceful = 1;
    public const int Lawful = 2;
    public const int Hostile = 3;
    public const int Carnage = 4;
    public const int Duel = 5;
    public const int Offense = 6;
    public const int Base = 7;
    public const int Locked = 14;
    public const int Match = 16;
}
