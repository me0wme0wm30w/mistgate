using Mistgate.Game.Combat;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.World;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Game.Gamemaster;

/// <summary>/weaken: every live monster of your zone drops to 1 HP (the next real hit kills it).</summary>
[GamemasterCommand("weaken")]
public sealed class GamemasterWeakenCommand(MonsterAiRegistry monsters) : IGamemasterCommand
{
    public async Task<string?> RunAsync(PacketContext ctx, PlayerEntity me, GamemasterArgs args)
    {
        if (monsters.ZoneOf(me) is not { } zone)
        {
            return "gm: no zone";
        }

        var weakened = new List<MonsterEntity>();
        foreach (var monster in zone.Monsters.Values)
        {
            lock (monster)
            {
                if (!monster.Dead)
                {
                    monster.Hp = 1;
                    weakened.Add(monster);
                }
            }
        }

        foreach (var monster in weakened)
        {
            await zone.SendAllAsync(PacketType.GameClientChangeInfo, monster.ToHpInfo());
        }

        return $"gm: {weakened.Count} monsters at 1 hp";
    }
}
