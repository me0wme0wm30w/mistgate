using Mistgate.Game.Arena;
using Mistgate.Game.CompetitiveRaids;
using Mistgate.Game.Instances;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Zone;

/// <summary>
/// CLIENT_WORLD_INSTANCE_DUNGEON_ENTER {world_boss_raid_id = INSTANCE_DUNGEON_INFO.DungeonId, is_party}: opens a
/// private instance (solo, or the caller's party into the same instance) via <see cref="InstanceService.EnterAsync"/>.
/// Failures answer WORLD_CLIENT_INSTANCE_DUNGEON_ENTER_ERROR. An Arena field or Competitive Raid id starts the caller's
/// party contest instead (<see cref="ArenaEntryService"/>, <see cref="CompeteRaidEntryService"/>).
/// </summary>
[Packet(PacketType.ClientWorldInstanceDungeonEnter)]
public sealed class InstanceDungeonEnterHandler(
    InstanceService instances,
    ArenaRulesRegistry arenaFields,
    CompeteRaidRulesRegistry competeRaids)
    : PacketHandler<CLIENT_WORLD_INSTANCE_DUNGEON_ENTER>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_INSTANCE_DUNGEON_ENTER req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        var error = await EnterAsync(ctx, (int)req.WorldBossRaidId, req.IsParty);
        if (error == 0) return;

        var enterError = new WORLD_CLIENT_INSTANCE_DUNGEON_ENTER_ERROR
        {
            ReceiveUserId = (ulong)characterId,
            ErrorId = error,
        };
        await ctx.SendAsync(PacketType.WorldClientInstanceDungeonEnterError, enterError);
    }

    private Task<int> EnterAsync(PacketContext ctx, int dungeonId, bool withParty)
    {
        if (arenaFields.IsField(dungeonId))
        {
            return ctx.Services.GetRequiredService<ArenaEntryService>().StartAsync(ctx, dungeonId);
        }

        if (competeRaids.IsRaid(dungeonId))
        {
            return ctx.Services.GetRequiredService<CompeteRaidEntryService>().StartAsync(ctx, dungeonId);
        }

        return instances.EnterAsync(ctx, dungeonId, withParty);
    }
}
