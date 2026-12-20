using Google.Protobuf;
using Mistgate.Game.Combat;
using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.DeadValley;

/// <summary>What the fighters of a Dead Valley battle are sent: score pushes, kill notices, packets to every fighter.</summary>
public static class DeadValleyBattleBroadcast
{
    /// <summary>The fighter's score to its team, the team standings to everyone.</summary>
    public static async Task PushAsync(DeadValleyBattle battle, DeadValleyFighter fighter)
    {
        GAME_CLIENT_DEADVALLEY_UPDATE_SCORE score;
        GAME_CLIENT_DEADVALLEY_NOTIFY_TEAM_RANK ranks;
        List<PlayerEntity> team;
        List<PlayerEntity> everyone;

        lock (battle)
        {
            score = new GAME_CLIENT_DEADVALLEY_UPDATE_SCORE { CharacterUid = (ulong)fighter.CharacterId, Score = fighter.Score };
            ranks = new GAME_CLIENT_DEADVALLEY_NOTIFY_TEAM_RANK();
            ranks.TeamRanks.AddRange(battle.TeamRanks());

            team = battle.TeamOf(fighter.Team)
                .Where(member => !member.Finished)
                .Select(member => member.Player)
                .OfType<PlayerEntity>()
                .ToList();
            everyone = ActivePlayers(battle);
        }

        await SendAsync(team, PacketType.GameClientDeadvalleyUpdateScore, score);
        await SendAsync(everyone, PacketType.GameClientDeadvalleyNotifyTeamRank, ranks);
    }

    /// <summary>The kill notice to every fighter of the battle, worded for each reader.</summary>
    public static async Task AnnounceKillAsync(DeadValleyBattle battle, DeadValleyFighter killer, DeadValleyFighter victim)
    {
        List<(PlayerEntity Reader, GAME_CLIENT_SYSTEM_MESSAGE Notice)> notices;
        lock (battle)
        {
            notices = battle.Fighters
                .Where(fighter => !fighter.Finished && fighter.Player is not null)
                .Select(fighter => (fighter.Player!, DeadValleyKillFeed.For(fighter, killer, victim)))
                .ToList();
        }

        foreach (var (reader, notice) in notices)
        {
            await reader.SendToAsync(PacketType.GameClientSystemMessage, notice);
        }
    }

    /// <summary>The players of the fighters whose battle time runs.</summary>
    public static List<PlayerEntity> ActivePlayers(DeadValleyBattle battle) =>
        battle.Fighters
            .Where(fighter => !fighter.Finished)
            .Select(fighter => fighter.Player)
            .OfType<PlayerEntity>()
            .ToList();

    /// <summary>One packet to each of <paramref name="players"/>.</summary>
    public static async Task SendAsync(IEnumerable<PlayerEntity> players, PacketType id, IMessage message)
    {
        foreach (var player in players)
        {
            await player.SendToAsync(id, message);
        }
    }

    /// <summary>The bead levels a dying fighter lost, to that fighter.</summary>
    public static Task SendLostBeadsAsync(PlayerEntity victim, IEnumerable<_buff_lv_info> lost)
    {
        var dropped = new GAME_CLIENT_DEADVALLEY_PLAYER_BUFF_INFO();
        dropped.DropBuffInfos.AddRange(lost);

        return victim.SendToAsync(PacketType.GameClientDeadvalleyPlayerBuffInfo, dropped);
    }

    /// <summary>A player's bead level as fighters are shown it.</summary>
    public static GAME_CLIENT_DEADVALLEY_BUFF_INFO BeadLevel(PlayerEntity player, bool maxed) => new()
    {
        CharUid = (ulong)player.CharacterId,
        BuffLv = player.DeadValleyBeadLevel,
        IsGetMaxLv = maxed,
    };
}
