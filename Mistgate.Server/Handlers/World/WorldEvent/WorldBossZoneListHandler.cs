using Mistgate.Game.Bosses;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.WorldEvent;

/// <summary>
/// CLIENT_WORLD_WORLD_BOSS_ZONE_LIST {BossId} -> WORLD_CLIENT_WORLD_BOSS_ZONE_LIST: the boss's stages (EVENT_TIMELINE
/// SpawnBossStage) on the player's world, each with its live player count and whether the boss is up there.
/// </summary>
[Packet(PacketType.ClientWorldWorldBossZoneList)]
public sealed class WorldBossZoneListHandler(WorldBossService bosses) : PacketHandler<CLIENT_WORLD_WORLD_BOSS_ZONE_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_WORLD_BOSS_ZONE_LIST req)
    {
        var (state, zones) = bosses.BossZones(req.BossId, ctx.Session.CharacterId ?? 0);

        var reply = new WORLD_CLIENT_WORLD_BOSS_ZONE_LIST { BossId = req.BossId, EventState = state };
        reply.ZoneList.AddRange(zones);

        await ctx.SendAsync(PacketType.WorldClientWorldBossZoneList, reply);
    }
}
