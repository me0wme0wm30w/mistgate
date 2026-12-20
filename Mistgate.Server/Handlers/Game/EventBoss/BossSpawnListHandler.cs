using Mistgate.Game.Bosses;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.EventBoss;

/// <summary>
/// CLIENT_GAME_BOSS_SPAWN_LIST -> GAME_CLIENT_BOSS_SPAWN_LIST: the scheduled bosses alive now in the zones of the
/// player's world.
/// </summary>
[Packet(PacketType.ClientGameBossSpawnList)]
public sealed class BossSpawnListHandler(WorldBossService bosses) : PacketHandler<CLIENT_GAME_BOSS_SPAWN_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_BOSS_SPAWN_LIST req)
    {
        var reply = new GAME_CLIENT_BOSS_SPAWN_LIST { Result = 0 };
        reply.BossTidList.AddRange(bosses.SpawnedBossIds(ctx.Session.CharacterId ?? 0));

        await ctx.SendAsync(PacketType.GameClientBossSpawnList, reply);
    }
}
