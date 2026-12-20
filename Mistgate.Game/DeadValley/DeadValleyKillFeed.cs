using Mistgate.Protocol;

namespace Mistgate.Game.DeadValley;

/// <summary>
/// The kill notice every fighter of the battle gets when a fighter defeats an enemy (GAME_CLIENT_SYSTEM_MESSAGE with the
/// Dead Valley kill strings of STRING_MESSAGE), worded for the reader:
///  - the killer: "You have defeated {victim}." (1290097);
///  - the killer's teammates: "{killer} has defeated {victim}" (1290098);
///  - the victim and its teammates: "{victim} has been killed by {killer}" (1290099);
///  - everyone else: "{killer} has defeated {victim}" (1290100).
/// </summary>
public static class DeadValleyKillFeed
{
    public const int YouDefeated = 1290097, AllyDefeated = 1290098, AllyKilled = 1290099, OtherDefeated = 1290100;

    public static GAME_CLIENT_SYSTEM_MESSAGE For(DeadValleyFighter reader, DeadValleyFighter killer, DeadValleyFighter victim)
    {
        (int StringId, string[] Args) notice = reader switch
        {
            _ when reader.CharacterId == killer.CharacterId => (YouDefeated, [victim.Name]),
            _ when reader.Team == killer.Team => (AllyDefeated, [killer.Name, victim.Name]),
            _ when reader.Team == victim.Team => (AllyKilled, [victim.Name, killer.Name]),
            _ => (OtherDefeated, [killer.Name, victim.Name]),
        };

        var message = new GAME_CLIENT_SYSTEM_MESSAGE { MessageStringId = notice.StringId };
        message.MessageArg.AddRange(notice.Args);

        return message;
    }
}
