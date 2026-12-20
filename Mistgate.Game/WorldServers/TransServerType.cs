namespace Mistgate.Game.WorldServers;

/// <summary>
/// Why the client opened a new Gateway socket; it decides what the client sends after GAME_CLIENT_AUTH:
/// 0 = normal login (lobby character list), 1 = expedition arrival (sends CLIENT_GAME_TRANS_SERVER_SELECT_CHARACTER),
/// 2 = return to the home world (CLIENT_GAME_TRANS_SERVER_RETURN_SELECT_CHARACTER), 3 = Domination server arrival (TRANS_SERVER_SELECT_CHARACTER).
/// </summary>
public enum TransServerType
{
    None = 0,
    Expedition = 1,
    Return = 2,
    Conquer = 3,
}
