using Mistgate.Game.Buffs;
using Mistgate.Game.World;

namespace Mistgate.Game.Combat.Monsters;

/// <summary>
/// Settles who a monster's strike left dead: the monster itself when the damage its victim reflected killed it (it dies the
/// way a buff kill does: kill rewards, the instance or contest check), then the player the strike killed.
/// </summary>
public sealed class StrikeCasualtyRegistry(BuffKillRegistry kills, PlayerDeathRegistry deaths)
{
    public async Task SettleAsync(Zone zone, MonsterEntity monster, StrikeAftermath aftermath, PlayerEntity? killedPlayer)
    {
        if (aftermath.MonsterKilledBy != 0)
        {
            await kills.KilledAsync(zone, monster, aftermath.MonsterKilledBy);
        }

        if (killedPlayer is not null)
        {
            await deaths.PlayerDiedAsync(zone, killedPlayer, monster);
        }
    }
}
