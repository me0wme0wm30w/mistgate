using Mistgate.Game.Bosses;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.WorldEvent;

/// <summary>
/// CLIENT_WORLD_WORLD_EVENT_BOSS_LIST {BossType, BoosAreaId} -> WORLD_CLIENT_WORLD_EVENT_BOSS_LIST: the timelines whose
/// boss is up on the player's world, and per boss its state with the seconds until it leaves or next appears.
/// </summary>
[Packet(PacketType.ClientWorldWorldEventBossList)]
public sealed class WorldEventBossListHandler(WorldBossService bosses)
    : PacketHandler<CLIENT_WORLD_WORLD_EVENT_BOSS_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_WORLD_EVENT_BOSS_LIST req)
    {
        var characterId = ctx.Session.CharacterId ?? 0;
        var reply = new WORLD_CLIENT_WORLD_EVENT_BOSS_LIST { BossType = req.BossType, BoosAreaId = req.BoosAreaId };

        var runningTimelines = bosses.Running(characterId).Select(window => window.Schedule.TimelineId);
        reply.RunEventList.AddRange(runningTimelines);
        reply.InfoList.AddRange(bosses.BossInfos(req.BossType, characterId));

        await ctx.SendAsync(PacketType.WorldClientWorldEventBossList, reply);
    }
}
