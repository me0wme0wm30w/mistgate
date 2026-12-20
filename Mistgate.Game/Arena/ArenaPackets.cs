using Mistgate.Protocol;

namespace Mistgate.Game.Arena;

/// <summary>
/// The Arena match packets: the standing count of both teams (GAME_CLIENT_NTF_BATTLE_USER_ALIVE_COUNT) and a round's
/// result with the round wins so far and every fighter's defeats (GAME_CLIENT_NTF_BATTLE_FIELD_ROUND_RESULT; team 1 is
/// "A", team 2 "B", round_win_team 0 = a drawn round). Build them under the match's lock.
/// </summary>
public static class ArenaPackets
{
    public static GAME_CLIENT_NTF_BATTLE_USER_ALIVE_COUNT AliveCount(ArenaMatch match, Func<long, bool> present)
    {
        return new GAME_CLIENT_NTF_BATTLE_USER_ALIVE_COUNT
        {
            RoundId = (uint)match.Round,
            ATeamAliveCount = (uint)match.Standing(1, present),
            BTeamAliveCount = (uint)match.Standing(2, present),
            ATeamCount = (uint)match.TeamOf(1).Count(),
            BTeamCount = (uint)match.TeamOf(2).Count(),
        };
    }

    public static GAME_CLIENT_NTF_BATTLE_FIELD_ROUND_RESULT RoundResult(ArenaMatch match, int roundWinner, bool matchOver)
    {
        var result = new GAME_CLIENT_NTF_BATTLE_FIELD_ROUND_RESULT
        {
            RoundId = (uint)match.Round,
            RoundWinTeam = (uint)roundWinner,
            ATeamWinCount = (uint)match.Wins(1),
            BTeamWinCount = (uint)match.Wins(2),
            IsEndRound = matchOver,
        };

        result.APartyMemberInfo.AddRange(match.TeamOf(1).Select(fighter => Member(match, fighter)));
        result.BPartyMemberInfo.AddRange(match.TeamOf(2).Select(fighter => Member(match, fighter)));

        return result;
    }

    private static _battle_field_user_reward_info Member(ArenaMatch match, ArenaFighter fighter) => new()
    {
        PartyUid = (ulong)match.PartyUid,
        UserUid = (ulong)fighter.CharacterId,
        Nickname = fighter.Name,
        ClassId = (uint)fighter.ClassId,
        Level = (uint)fighter.Level,
        Killcount = (uint)fighter.Kills,
    };
}
