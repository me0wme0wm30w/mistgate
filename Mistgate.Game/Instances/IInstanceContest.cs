using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.World;
using Mistgate.Net.Handling;

namespace Mistgate.Game.Instances;

/// <summary>
/// A contest played inside a private instance (Arena match, Competitive Raid) that runs the instance's clock and its
/// end itself: an arrival gets the contest's own timers instead of the dungeon time limit, and a monster death goes to
/// the contest instead of the dungeon clear check.
/// </summary>
public interface IInstanceContest
{
    /// <summary>A player arrived in the contest's instance (after END_LOADING).</summary>
    Task OnEnteredAsync(PacketContext ctx, PlayerEntity player, InstanceZone instance);

    /// <summary>A monster of the contest's instance died.</summary>
    Task OnMonsterKilledAsync(InstanceZone instance, MonsterEntity monster);
}
