using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.World;

namespace Mistgate.Game.Guilds.Coop;

/// <summary>A summoned coop boss of one guild, from its summon until it is killed or its time runs out.</summary>
public sealed class CoopBossFight
{
    public required long GuildId { get; init; }

    public required CoopBossDef Boss { get; init; }

    public required Zone Zone { get; init; }

    public required MonsterEntity Monster { get; init; }

    public required DateTime LeavesAt { get; init; }

    /// <summary>Its end (kill or leaving) has been handled.</summary>
    public bool Ended { get; set; }
}
