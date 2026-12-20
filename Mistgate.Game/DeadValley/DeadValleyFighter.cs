using Mistgate.Game.World;

namespace Mistgate.Game.DeadValley;

/// <summary>One participant of a Dead Valley battle: its team, who it is and what it scored so far.</summary>
public sealed class DeadValleyFighter
{
    public required long CharacterId { get; init; }

    /// <summary>Team (party_header_type), 1-based.</summary>
    public required int Team { get; init; }

    public required string Name { get; init; }

    public int ClassId { get; init; }

    /// <summary>Home world of the character.</summary>
    public int WorldId { get; init; }

    /// <summary>
    /// The fighter's latest world entity (replaced when it re-enters the valley); null after a restart until the fighter
    /// is back in the valley.
    /// </summary>
    public PlayerEntity? Player { get; set; }

    public int Score { get; set; }

    public int Kills { get; set; }

    public int Deaths { get; set; }

    /// <summary>The fighter's battle time is over and its result was given.</summary>
    public bool Finished { get; set; }

    public static DeadValleyFighter Of(PlayerEntity player, int team) => new()
    {
        CharacterId = player.CharacterId,
        Team = team,
        Name = player.Name,
        ClassId = player.ClassId,
        WorldId = player.WorldId,
        Player = player,
    };

    /// <summary>The fighter is seen as an ordinary player again.</summary>
    public void LeaveValleyLook()
    {
        if (Player is { } player)
        {
            player.DeadValleyTeam = 0;
            player.DeadValleyBeadLevel = 0;
        }
    }
}
